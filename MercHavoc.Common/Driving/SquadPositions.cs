using System;
using System.Collections.Generic;
using System.Numerics;
using MercHavoc.Common.Orders;

namespace MercHavoc.Common.Driving;

/// <summary>
///     An arc of spots round an anchor: <see cref="Radius" /> from it, facing along <see cref="Facing" /> (any length), the spots
///     <see cref="Spacing" /> apart. What the arc stands for is the caller's: round the threat facing the leader on Engage, round
///     the hunted point facing the group for an enemy group.
/// </summary>
public readonly record struct SquadArc(Vector2 Anchor, Vector2 Facing, float Radius, float Spacing);

/// <summary>
///     A position a group holds: at <see cref="Point" />, facing along <see cref="Facing" /> (any length), in
///     <see cref="Shape" />, the places at least <see cref="Spacing" /> apart. A line has its middle at the point, a wedge its tip
///     and a column its head; an arc bends round the point on the side it faces, half round it at most. One alone stands at
///     the point.
/// </summary>
public readonly record struct SquadPost(Vector2 Point, Vector2 Facing, PositionShape Shape, float Spacing)
{
    // The way round the point between two places of an arc, while they are few enough for it.
    private const float ArcStep = MathF.PI / 3f;

    /// <summary>The place <paramref name="index" />, from 0, of <paramref name="count" /> on open ground.</summary>
    public Vector2 Place(int index, int count)
    {
        var ahead = Facing == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(Facing);
        var left = new Vector2(-ahead.Y, ahead.X);
        var fromMiddle = index - (count - 1) / 2f;
        switch (Shape)
        {
            case PositionShape.Line:
                return Point + left * fromMiddle * Spacing;
            case PositionShape.Column:
                return Point - ahead * index * Spacing;
            case PositionShape.Wedge:
                var back = (index + 1) / 2 * Spacing / MathF.Sqrt(2f);
                return Point - ahead * back + left * (index % 2 == 1 ? back : -back);
            default:
                if (count < 2)
                    return Point;
                var step = MathF.Min(ArcStep, MathF.PI / (count - 1));
                var radius = Spacing / (2f * MathF.Sin(step / 2f));
                return Point + (ahead * MathF.Cos(fromMiddle * step) + left * MathF.Sin(fromMiddle * step)) * radius;
        }
    }
}

/// <summary>
///     The ground the player fires over: within <see cref="Width" /> of the line from <see cref="From" /> to <see cref="To" />,
///     widening by <see cref="Cone" /> degrees either side as it goes out, between its two ends.
/// </summary>
public readonly record struct FireLane(Vector2 From, Vector2 To, float Width, float Cone)
{
    /// <summary>True when <paramref name="point" /> lies in the lane.</summary>
    public bool Holds(Vector2 point)
    {
        var line = To - From;
        var length = line.Length();
        if (length <= 0f)
            return false;
        var ahead = line / length;
        var along = Vector2.Dot(point - From, ahead);
        if (along < 0f || along > length)
            return false;
        var off = MathF.Abs(ahead.X * (point.Y - From.Y) - ahead.Y * (point.X - From.X));
        return off < HalfWidth(along);
    }

    /// <summary>
    ///     <paramref name="point" /> when it lies outside the lane, else the point beside it as far along, <paramref name="room" />
    ///     beyond its edge on the side nearer the point (the left of the line when on it).
    /// </summary>
    public Vector2 Clear(Vector2 point, float room)
    {
        if (!Holds(point))
            return point;
        var ahead = Vector2.Normalize(To - From);
        var along = Vector2.Dot(point - From, ahead);
        var left = new Vector2(-ahead.Y, ahead.X);
        var side = Vector2.Dot(point - From, left) >= 0f ? 1f : -1f;
        return From + ahead * along + left * side * (HalfWidth(along) + room);
    }

    /// <summary>True when the straight way between two points passes through the lane.</summary>
    public bool Crosses(Vector2 from, Vector2 to)
    {
        var length = Vector2.Distance(From, To);
        if (length <= 0f)
            return false;
        var ahead = (To - From) / length;
        var widening = MathF.Tan(Cone * MathF.PI / 180f);
        var offset = new Vector2(Vector2.Dot(From, ahead), ahead.X * From.Y - ahead.Y * From.X);
        var (a, b) = (Local(from), Local(to));
        // The part of the way, from 0 to 1, within each of the lane's four edges.
        var (enters, leaves) = (0f, 1f);
        Keep(a.X, b.X);
        Keep(length - a.X, length - b.X);
        Keep(Width + widening * a.X - a.Y, Width + widening * b.X - b.Y);
        Keep(Width + widening * a.X + a.Y, Width + widening * b.X + b.Y);
        return enters < leaves;

        Vector2 Local(Vector2 point) => new(Vector2.Dot(point, ahead) - offset.X, ahead.X * point.Y - ahead.Y * point.X - offset.Y);

        void Keep(float start, float end)
        {
            if (start <= 0f && end <= 0f)
                enters = 1f;
            else if (start < 0f)
                enters = MathF.Max(enters, start / (start - end));
            else if (end < 0f)
                leaves = MathF.Min(leaves, start / (start - end));
        }
    }

    /// <summary>How far the lane reaches to either side <paramref name="along" /> from where it begins.</summary>
    public float HalfWidth(float along) => Width + along * MathF.Tan(Cone * MathF.PI / 180f);
}

/// <summary>
///     Where the members of a group stand: one spot each on a <see cref="SquadArc" /> or in a <see cref="SquadPost" />, given
///     to them by least total travel (so their ways don't cross), a column's in the order they are in along it.
///     An arc's spots are its middle first and then alternately either side, leaving out spots in the player's
///     <see cref="FireLane" /> and spots the caller can't use. They are kept until the members change, the anchor moves
///     <see cref="Shift" /> or more, the facing turns <see cref="Turn" /> degrees or more, or a kept spot falls in the lane or can
///     no longer be used. Members beyond the spots that can be used get none.
///     A post's places are those of its shape for as many members as there are, each that can't be used moved to the nearest
///     that can. They are kept until the members or the post change, so the others close up when one leaves.
///     Laying out allocates nothing.
/// </summary>
public sealed class SquadPositions
{
    /// <summary>The most members that get a spot.</summary>
    public const int MaxMembers = 8;

    /// <summary>How far the anchor moves before the spots are laid afresh.</summary>
    public const float Shift = 6f;

    /// <summary>How far the facing turns before the spots are laid afresh, in degrees.</summary>
    public const float Turn = 20f;

    /// <summary>The furthest round from the arc's middle a spot lies, in degrees.</summary>
    public const float Sweep = 150f;

    // Members up to this many weigh every order; more take the nearest pairs first.
    private const int Exhaustive = 6;
    private const int Candidates = 2 * MaxMembers + 9;

    // Where a place that can be used is looked for round one that can't: rings this far apart, out to the last.
    private const float RingStep = 1.5f;
    private const int Rings = 40;
    private const int Directions = 24;

    // How much nearer than the spacing two places may be, for rounding.
    private const float Rounding = 0.01f;

    // How far along the arc a spot moves to a better one, nearest first.
    private static readonly float[] Shifts = [0f, 2f, -2f, 4f, -4f, 6f, -6f];

    private readonly int[] _members = new int[MaxMembers];
    private readonly int[] _ids = new int[MaxMembers];
    private readonly Vector2[] _spots = new Vector2[MaxMembers];
    private readonly Vector2[] _free = new Vector2[MaxMembers];
    private readonly int[] _order = new int[MaxMembers];
    private readonly int[] _best = new int[MaxMembers];
    private readonly int[] _counters = new int[MaxMembers];
    private readonly bool[] _taken = new bool[MaxMembers];
    private int _memberCount;
    private readonly bool[] _placed = new bool[MaxMembers];
    private SquadArc _laid;
    private bool _hasLaid;
    private SquadPost? _post;

    /// <summary>How many members have a spot.</summary>
    public int Count { get; private set; }

    /// <summary>The spot of the member <paramref name="id" />; false for one without a spot.</summary>
    public bool TryGet(int id, out Vector2 spot)
    {
        for (var i = 0; i < Count; i++)
            if (_ids[i] == id)
            {
                spot = _spots[i];
                return true;
            }

        spot = default;
        return false;
    }

    /// <summary>Forgets every spot.</summary>
    public void Clear()
    {
        Count = 0;
        _memberCount = 0;
        _hasLaid = false;
        _post = null;
    }

    /// <summary>
    ///     Gives the <paramref name="members" /> (an id and where it is; the first <see cref="MaxMembers" />) the places of the
    ///     <paramref name="post" />, unless they have them. A place where <paramref name="usable" /> doesn't hold moves to the
    ///     nearest where it does, clear of the other places by the post's spacing; without one within reach it stays.
    /// </summary>
    public void Lay(SquadPost post, IReadOnlyList<(int Id, Vector2 Position)> members, Func<Vector2, bool> usable)
    {
        var count = Math.Min(members.Count, MaxMembers);
        if (_post == post && SameMembers(members, count))
            return;

        _post = post;
        _hasLaid = false;
        for (var i = 0; i < count; i++)
        {
            _free[i] = post.Place(i, count);
            _placed[i] = usable(_free[i]);
        }

        for (var i = 0; i < count; i++)
            if (!_placed[i])
            {
                _free[i] = Nearest(_free[i], count, post.Spacing - Rounding, usable) ?? _free[i];
                _placed[i] = true;
            }

        Count = count;
        Hand(members, count);
    }

    /// <summary>
    ///     Gives the <paramref name="members" /> (an id and where it is; the first <see cref="MaxMembers" />) spots on the
    ///     <paramref name="arc" />, out of the <paramref name="lane" /> and where <paramref name="usable" /> holds, unless the
    ///     present spots still serve. A spot where <paramref name="better" /> doesn't hold moves along the arc to one near it where
    ///     it does, if there is one.
    /// </summary>
    public void Lay(SquadArc arc, IReadOnlyList<(int Id, Vector2 Position)> members, FireLane? lane, Func<Vector2, bool> usable, Func<Vector2, bool>? better = null)
    {
        var count = Math.Min(members.Count, MaxMembers);
        if (!Stale(arc, members, count, lane, usable))
            return;

        _laid = arc;
        _hasLaid = true;
        _post = null;
        Count = Math.Min(count, Free(arc, count, lane, usable, better));
        Hand(members, count);
    }

    // Gives the spots of _free, as many as Count, to the members.
    private void Hand(IReadOnlyList<(int Id, Vector2 Position)> members, int count)
    {
        _memberCount = count;
        for (var i = 0; i < count; i++)
            _members[i] = members[i].Id;
        if (count <= Exhaustive)
            Exhaust(members, count);
        else
            Greedy(members, count);
        for (var i = 0; i < Count; i++)
        {
            _ids[i] = members[_best[i]].Id;
            _spots[i] = _free[i];
        }
    }

    private bool Stale(SquadArc arc, IReadOnlyList<(int Id, Vector2 Position)> members, int count, FireLane? lane, Func<Vector2, bool> usable)
    {
        if (!_hasLaid || !SameMembers(members, count) || Vector2.Distance(arc.Anchor, _laid.Anchor) >= Shift ||
            MathF.Abs(arc.Radius - _laid.Radius) >= Shift || Turned(arc.Facing, _laid.Facing))
            return true;
        for (var i = 0; i < Count; i++)
            if (lane is { } l && l.Holds(_spots[i]) || !usable(_spots[i]))
                return true;
        return false;
    }

    private bool SameMembers(IReadOnlyList<(int Id, Vector2 Position)> members, int count)
    {
        if (count != _memberCount)
            return false;
        for (var i = 0; i < count; i++)
            if (Array.IndexOf(_members, members[i].Id, 0, _memberCount) < 0)
                return false;
        return true;
    }

    // The nearest usable point to the place, apart from the places of the members that have one; null without one in the rings.
    private Vector2? Nearest(Vector2 place, int count, float apart, Func<Vector2, bool> usable)
    {
        for (var ring = 0; ring <= Rings; ring++)
            for (var i = 0; i < (ring == 0 ? 1 : Directions); i++)
            {
                var angle = i * 2f * MathF.PI / Directions;
                var point = place + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * ring * RingStep;
                if (Apart(point, count, apart) && usable(point))
                    return point;
            }

        return null;
    }

    private bool Apart(Vector2 point, int count, float apart)
    {
        for (var i = 0; i < count; i++)
            if (_placed[i] && Vector2.Distance(_free[i], point) < apart)
                return false;
        return true;
    }

    private static bool Turned(Vector2 facing, Vector2 laid)
    {
        if (facing == Vector2.Zero || laid == Vector2.Zero)
            return facing != laid;
        return Vector2.Dot(Vector2.Normalize(facing), Vector2.Normalize(laid)) <= MathF.Cos(Turn * MathF.PI / 180f);
    }

    // Fills _free with up to count spots of the arc, middle first; returns how many. One that can be used but isn't a better one
    // moves along the arc to the nearest that is, as far as the shifts go, or stays without one. One that can't be used is left out
    // rather than moved: beside a fire lane it would end up at the very edge of it.
    private int Free(SquadArc arc, int count, FireLane? lane, Func<Vector2, bool> usable, Func<Vector2, bool>? better)
    {
        var facing = arc.Facing == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(arc.Facing);
        var step = 2f * MathF.Asin(Math.Min(1f, arc.Spacing / (2f * arc.Radius)));
        var apart = MathF.Min(arc.Spacing, 2f * arc.Radius) - Rounding;
        var found = 0;
        for (var k = 0; k < Candidates && found < count; k++)
        {
            var steps = k == 0 ? 0 : k % 2 == 1 ? -(k + 1) / 2 : k / 2;
            var angle = steps * step;
            if (MathF.Abs(angle) > Sweep * MathF.PI / 180f)
                break;
            var laid = At(angle);
            if (!Serves(laid))
                continue;
            Vector2? spot = better == null ? laid : null;
            for (var i = 0; better != null && i < Shifts.Length; i++)
            {
                var point = At(angle + Shifts[i] / arc.Radius);
                if (!Clear(point, found, apart) || !Serves(point))
                    continue;
                spot ??= point;
                if (!better(point))
                    continue;
                spot = point;
                break;
            }

            if (spot is { } taken)
                _free[found++] = taken;
        }

        return found;

        bool Serves(Vector2 point) => !(lane is { } l && l.Holds(point)) && usable(point);

        Vector2 At(float angle)
        {
            var (sin, cos) = (MathF.Sin(angle), MathF.Cos(angle));
            return arc.Anchor + new Vector2(facing.X * cos - facing.Y * sin, facing.X * sin + facing.Y * cos) * arc.Radius;
        }
    }

    private bool Clear(Vector2 point, int found, float apart)
    {
        for (var i = 0; i < found; i++)
            if (Vector2.Distance(_free[i], point) < apart)
                return false;
        return true;
    }

    // Weighs every order of the members (Heap's algorithm): _best[i] is the member that takes spot i, for the least total
    // travel over the spots there are.
    private void Exhaust(IReadOnlyList<(int Id, Vector2 Position)> members, int count)
    {
        for (var i = 0; i < count; i++)
        {
            _order[i] = i;
            _best[i] = i;
            _counters[i] = 0;
        }

        var least = Travel(members);
        var at = 0;
        while (at < count)
        {
            if (_counters[at] < at)
            {
                var other = at % 2 == 0 ? 0 : _counters[at];
                (_order[other], _order[at]) = (_order[at], _order[other]);
                var travel = Travel(members);
                if (travel < least)
                {
                    least = travel;
                    Array.Copy(_order, _best, count);
                }

                _counters[at]++;
                at = 0;
            }
            else
            {
                _counters[at] = 0;
                at++;
            }
        }
    }

    // Along a column the travel is about the same whoever takes which place; the squares of the ways are least when the
    // members keep the order they are in, so one ahead doesn't go back past the others.
    private float Travel(IReadOnlyList<(int Id, Vector2 Position)> members)
    {
        var travel = 0f;
        for (var i = 0; i < Count; i++)
        {
            var way = Vector2.DistanceSquared(members[_order[i]].Position, _free[i]);
            travel += _post is { Shape: PositionShape.Column } ? way : MathF.Sqrt(way);
        }

        return travel;
    }

    // Takes the nearest member and spot pair while spots are left.
    private void Greedy(IReadOnlyList<(int Id, Vector2 Position)> members, int count)
    {
        Array.Clear(_taken, 0, count);
        var spots = Count;
        for (var spot = 0; spot < spots; spot++)
            _best[spot] = -1;
        for (var round = 0; round < spots; round++)
        {
            var (bestMember, bestSpot, least) = (-1, -1, float.MaxValue);
            for (var member = 0; member < count; member++)
            {
                if (_taken[member])
                    continue;
                for (var spot = 0; spot < spots; spot++)
                {
                    if (_best[spot] >= 0)
                        continue;
                    var way = Vector2.DistanceSquared(members[member].Position, _free[spot]);
                    if (way < least)
                        (bestMember, bestSpot, least) = (member, spot, way);
                }
            }

            _taken[bestMember] = true;
            _best[bestSpot] = bestMember;
        }
    }
}
