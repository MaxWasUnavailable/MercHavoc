using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>A member of a group round a ward: its id, where it is and how fast it can drive (0 when that isn't known).</summary>
public readonly record struct ScreenMember(int Id, Vector2 Position, float TopSpeed);

/// <summary>A ward that drives, with the vehicles that drive behind it.</summary>
/// <param name="Column">Where the vehicles of its column are, from the ward back to the last; the ward alone without one behind it.</param>
/// <param name="Heading">The way the last one drives, of any length but zero.</param>
/// <param name="Velocity">The ward's velocity.</param>
public readonly record struct WardConvoy(IReadOnlyList<Vector2> Column, Vector2 Heading, Vector2 Velocity)
{
    /// <summary>How far behind one vehicle the next of its column drives at most.</summary>
    public const float Gap = 35f;

    // The cosine of the angle off straight behind beyond which a vehicle is beside another; one that comes round a square corner
    // is still behind.
    private const float Abreast = 0.2f;

    // How far to either side the column reaches for a way that crosses it. A way from straight behind it to its side doesn't.
    private const float HalfWidth = 1f;

    /// <summary>Where the last vehicle of the column is.</summary>
    public Vector2 Tail => Column[Column.Count - 1];

    /// <summary>True if the straight way between two points crosses the column, from the ward back to its last vehicle.</summary>
    public bool IsCrossed(Vector2 from, Vector2 to)
    {
        for (var i = 1; i < Column.Count; i++)
            if (new FireLane(Column[i], Column[i - 1], HalfWidth, 0f).Crosses(from, to))
                return true;
        return false;
    }

    /// <summary>
    ///     The convoy of a ward at <paramref name="ward" /> that heads along <paramref name="heading" /> and drives at
    ///     <paramref name="velocity" />: from the ward back to the nearest of the <paramref name="others" /> behind it within
    ///     <see cref="Gap" />, and on from that one, while there is one.
    /// </summary>
    public static WardConvoy Behind(Vector2 ward, Vector2 heading, IEnumerable<Vector2> others, Vector2 velocity)
    {
        var way = Vector2.Normalize(heading);
        var column = new List<Vector2> { ward };
        var left = new List<Vector2>(others);
        while (true)
        {
            var tail = column[^1];
            var next = -1;
            for (var i = 0; i < left.Count; i++)
            {
                var distance = Vector2.Distance(left[i], tail);
                if (distance <= Gap && Vector2.Dot(way, tail - left[i]) > distance * Abreast && (next < 0 || distance < Vector2.Distance(left[next], tail)))
                    next = i;
            }

            if (next < 0)
                return new WardConvoy(column, way, velocity);
            way = Vector2.Normalize(tail - left[next]);
            column.Add(left[next]);
            left.RemoveAt(next);
        }
    }
}

/// <summary>
///     Where the members of a group stand round a ward, an escorted unit or a site: on an arc <see cref="Radius" /> from it, facing
///     the opponent or the way it heads, by <see cref="SquadPositions" />. The places move along with the ward. While the ground
///     has no place on the arc for each of them, as in a narrow way, they file behind the ward, away from where they face, and try
///     the arc again every <see cref="Retry" /> seconds. Round a ward that drives (<see cref="WardConvoy" />) only those without a
///     place on the arc they can drive to without crossing its column file, and those slower than the ward, behind the last vehicle of its column. One of them that is ahead of
///     that vehicle lets the column pass: it waits where it is, or beside the column's way when it is on it. Where there is no
///     room to wait, it drives along with the ward.
/// </summary>
public sealed class WardScreen
{
    /// <summary>How often members that file look for places on the arc, in seconds.</summary>
    public const float Retry = 3f;

    // The part of a slow member's top speed below which the ward has to drive for the member to keep up again.
    private const float KeepsUp = 0.75f;

    // How far behind itself a member that waits has its place, in seconds of the ward's driving: the place moves along with the
    // ward until it is laid again, and a member waits while the place it will have is behind it (KeepPace).
    private const float WaitSeconds = KeepPace.Horizon + 1f;

    // How far off a member on the column's way looks for room beside it, and in what steps.
    private const float AsideStep = 1.5f;
    private const int AsideSteps = 10;

    // The room between the ward's hull and those of the members.
    private const float Room = 3f * GiveWay.Margin;

    // The widest step round the ward between two members, in radians.
    private const float WidestStep = 2f * MathF.PI / 3f;

    private readonly SquadPositions _arc = new();
    private readonly SquadPositions _file = new();
    private readonly List<(int Id, Vector2 Position)> _onArc = [];
    private readonly List<(int Id, Vector2 Position)> _inFile = [];
    private readonly HashSet<int> _slow = [];

    // Those that found no place on the arc.
    private readonly HashSet<int> _placeless = [];

    // Where those in the file that let the column pass go meanwhile.
    private readonly Dictionary<int, Vector2> _passed = new();
    private Vector2 _fileStart;
    private Vector2 _fileFacing;
    private float _nextArc;

    /// <summary>True while members file.</summary>
    public bool Files => _inFile.Count > 0;

    /// <summary>
    ///     How far from the middle of a ward that reaches <paramref name="ward" /> the members stand, the widest of which reaches
    ///     <paramref name="member" />: at least <paramref name="distance" />.
    /// </summary>
    public static float Radius(float ward, float member, float distance) => MathF.Max(distance, ward + member + Room);

    /// <summary>
    ///     How far apart <paramref name="count" /> members stand to look all ways from <paramref name="radius" /> round a ward, at
    ///     least <paramref name="distance" />.
    /// </summary>
    public static float AllRound(int count, float radius, float distance) =>
        MathF.Max(distance, 2f * radius * MathF.Sin(MathF.Min(WidestStep, 2f * MathF.PI / Math.Max(count, 1)) / 2f));

    /// <summary>True if <paramref name="point" /> is nearer than <paramref name="room" /> to the <paramref name="way" /> through its points.</summary>
    public static bool IsOnWay(Vector2 point, IReadOnlyList<Vector2> way, float room)
    {
        for (var i = 1; i < way.Count; i++)
        {
            var leg = way[i] - way[i - 1];
            var part = leg == Vector2.Zero ? 0f : Math.Clamp(Vector2.Dot(point - way[i - 1], leg) / leg.LengthSquared(), 0f, 1f);
            if (Vector2.Distance(point, way[i - 1] + leg * part) < room)
                return true;
        }

        return false;
    }

    /// <summary>
    ///     Gives the <paramref name="members" /> their places round the ward at <paramref name="ward" />, facing along
    ///     <paramref name="facing" />, unless the present ones still serve: on the arc out of the <paramref name="lane" /> and where
    ///     <paramref name="beside" /> holds, or in the file where <paramref name="behind" /> does. <paramref name="convoy" /> is
    ///     null for a site and for a unit that stands with none behind it.
    /// </summary>
    public void Lay(float time, Vector2 ward, Vector2 facing, float radius, float spacing, IReadOnlyList<ScreenMember> members,
        FireLane? lane, Func<Vector2, bool> beside, Func<Vector2, bool> behind, WardConvoy? convoy = null)
    {
        if (_placeless.Count > 0 && time >= _nextArc)
        {
            _placeless.Clear();
            _arc.Clear();
            _file.Clear();
        }

        _passed.Clear();
        FindSlow(members, convoy);
        Sort(members, ward, convoy != null);
        if (_onArc.Count > 0)
        {
            FireLane? moved = lane is { } l ? new FireLane(l.From - ward, l.To - ward, l.Width, l.Cone) : null;
            _arc.Lay(new SquadArc(Vector2.Zero, facing, radius, spacing), _onArc, moved, point => beside(point + ward));
            var before = _placeless.Count;
            foreach (var (id, at) in _onArc)
                if (!_arc.TryGet(id, out var place) || convoy?.IsCrossed(at + ward, place + ward) == true)
                    _placeless.Add(id);
            if (_placeless.Count > before)
            {
                _nextArc = time + Retry;
                Sort(members, ward, convoy != null);
            }
        }

        if (_inFile.Count == 0)
        {
            _file.Clear();
            return;
        }

        var start = convoy is { } driving ? driving.Tail - ward : Vector2.Zero;
        var heading = Vector2.Normalize(convoy?.Heading ?? facing);
        if (_file.Count == 0 || Vector2.Distance(start, _fileStart) >= SquadPositions.Shift ||
            Vector2.Dot(heading, _fileFacing) <= MathF.Cos(SquadPositions.Turn * MathF.PI / 180f))
            (_fileStart, _fileFacing) = (start, heading);
        foreach (var (id, _) in _inFile)
            if (_file.TryGet(id, out var place) && !behind(place + ward))
            {
                _file.Clear();
                break;
            }

        _file.Lay(new SquadPost(_fileStart - _fileFacing * radius, _fileFacing, Orders.PositionShape.Column, spacing), _inFile, point => behind(point + ward));
        if (convoy is not { } passing || passing.Velocity.Length() < GiveWay.Moving)
            return;
        // A ward alone passes the way it drives, which isn't the column's heading when the members face another way.
        var way = passing.Column.Count > 1 ? heading : Vector2.Normalize(passing.Velocity);
        foreach (var (id, offset) in _inFile)
            if (Vector2.Dot(offset + ward - passing.Tail, way) > 0f)
                _passed[id] = LetPass(offset + ward, way, passing.Velocity, behind) - ward;
    }

    // The place, which moves along with the ward, that has a member ahead of the last vehicle let the column pass: behind it to
    // wait, beside the column's way, or where it is to drive along.
    private static Vector2 LetPass(Vector2 at, Vector2 heading, Vector2 velocity, Func<Vector2, bool> usable)
    {
        if (usable(at))
        {
            var back = at - velocity * WaitSeconds;
            return usable(back) ? back : at;
        }

        var left = new Vector2(-heading.Y, heading.X);
        for (var step = 1; step <= AsideSteps; step++)
        {
            if (usable(at + left * step * AsideStep))
                return at + left * step * AsideStep;
            if (usable(at - left * step * AsideStep))
                return at - left * step * AsideStep;
        }

        return at;
    }

    /// <summary>Forgets the places, so that they are laid afresh.</summary>
    public void Clear()
    {
        _arc.Clear();
        _file.Clear();
        _onArc.Clear();
        _inFile.Clear();
        _placeless.Clear();
        _passed.Clear();
    }

    /// <summary>The place of the member <paramref name="id" /> round the ward at <paramref name="ward" />; false for one without a place.</summary>
    public bool TryGet(int id, Vector2 ward, out Vector2 place)
    {
        if (_passed.TryGetValue(id, out var passing))
        {
            place = passing + ward;
            return true;
        }

        var found = (_inFile.Exists(member => member.Id == id) ? _file : _arc).TryGet(id, out var offset);
        place = offset + ward;
        return found;
    }

    // A member is slow from when the ward outruns it until the ward drives well below its top speed.
    private void FindSlow(IReadOnlyList<ScreenMember> members, WardConvoy? convoy)
    {
        var speed = convoy?.Velocity.Length() ?? 0f;
        foreach (var member in members)
            if (member.TopSpeed > 0f && speed > member.TopSpeed)
                _slow.Add(member.Id);
            else if (speed < member.TopSpeed * KeepsUp)
                _slow.Remove(member.Id);
    }

    // The members for the arc and those for the file: by a ward that drives the slow and the placeless ones, else all once one
    // is placeless.
    private void Sort(IReadOnlyList<ScreenMember> members, Vector2 ward, bool drives)
    {
        _onArc.Clear();
        _inFile.Clear();
        for (var i = 0; i < Math.Min(members.Count, SquadPositions.MaxMembers); i++)
        {
            var (id, position, _) = members[i];
            var files = drives ? _slow.Contains(id) || _placeless.Contains(id) : _placeless.Count > 0;
            (files ? _inFile : _onArc).Add((id, position - ward));
        }
    }
}
