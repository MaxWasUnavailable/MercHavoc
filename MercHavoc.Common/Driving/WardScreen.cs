using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Where the members of a group stand round a ward, an escorted unit or a site: on an arc <see cref="Radius" /> from it, facing
///     the opponent or the way it heads, by <see cref="SquadPositions" />. The places move along with the ward. While the ground
///     has no place on the arc for each of them, as in a narrow way, they file behind the ward, away from where they face, and try
///     the arc again every <see cref="Retry" /> seconds.
/// </summary>
public sealed class WardScreen
{
    /// <summary>How often members that file look for places on the arc, in seconds.</summary>
    public const float Retry = 3f;

    // The room between the ward's hull and those of the members.
    private const float Room = 3f * GiveWay.Margin;

    // The widest step round the ward between two members, in radians.
    private const float WidestStep = 2f * MathF.PI / 3f;

    private readonly SquadPositions _places = new();
    private readonly List<(int Id, Vector2 Position)> _members = [];
    private Vector2 _fileFacing;
    private float _nextArc;

    /// <summary>True while the members file behind the ward.</summary>
    public bool Files { get; private set; }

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
    ///     Gives the <paramref name="members" /> (an id and where it is) their places round the ward at <paramref name="ward" />,
    ///     facing along <paramref name="facing" />, unless the present ones still serve: on the arc out of the
    ///     <paramref name="lane" /> and where <paramref name="beside" /> holds, or in the file where <paramref name="behind" /> does.
    /// </summary>
    public void Lay(float time, Vector2 ward, Vector2 facing, float radius, float spacing, IReadOnlyList<(int Id, Vector2 Position)> members,
        FireLane? lane, Func<Vector2, bool> beside, Func<Vector2, bool> behind)
    {
        _members.Clear();
        foreach (var (id, position) in members)
            _members.Add((id, position - ward));
        var count = Math.Min(_members.Count, SquadPositions.MaxMembers);

        if (!Files || time >= _nextArc)
        {
            FireLane? moved = lane is { } l ? new FireLane(l.From - ward, l.To - ward, l.Width, l.Cone) : null;
            var arc = new SquadArc(Vector2.Zero, facing, radius, spacing);
            if (Files)
                _places.Clear();
            _places.Lay(arc, _members, moved, point => beside(point + ward));
            if (_places.Count == count)
            {
                Files = false;
                return;
            }

            Files = true;
            _nextArc = time + Retry;
            _fileFacing = facing;
        }

        if (Vector2.Dot(Vector2.Normalize(facing), Vector2.Normalize(_fileFacing)) <= MathF.Cos(SquadPositions.Turn * MathF.PI / 180f))
            _fileFacing = facing;
        for (var i = 0; i < count; i++)
            if (_places.TryGet(_members[i].Id, out var place) && !behind(place + ward))
            {
                _places.Clear();
                break;
            }

        _places.Lay(new SquadPost(-Vector2.Normalize(_fileFacing) * radius, _fileFacing, Orders.PositionShape.Column, spacing), _members, point => behind(point + ward));
    }

    /// <summary>Forgets the places, so that they are laid afresh.</summary>
    public void Clear()
    {
        _places.Clear();
        Files = false;
    }

    /// <summary>The place of the member <paramref name="id" /> round the ward at <paramref name="ward" />; false for one without a place.</summary>
    public bool TryGet(int id, Vector2 ward, out Vector2 place)
    {
        var found = _places.TryGet(id, out var offset);
        place = offset + ward;
        return found;
    }
}
