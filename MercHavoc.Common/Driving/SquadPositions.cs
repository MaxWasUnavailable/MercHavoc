using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     An arc of spots round an anchor: <see cref="Radius" /> from it, facing along <see cref="Facing" /> (any length), the spots
///     <see cref="Spacing" /> apart. What the arc stands for is the caller's: round the threat facing the leader on Engage, round
///     the hunted point facing the group for an enemy group; a squad order would place it at its own point.
/// </summary>
public readonly record struct SquadArc(Vector2 Anchor, Vector2 Facing, float Radius, float Spacing);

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

    private float HalfWidth(float along) => Width + along * MathF.Tan(Cone * MathF.PI / 180f);
}

/// <summary>
///     Where the members of a group stand: one spot each on a <see cref="SquadArc" />, the arc's middle first and then
///     alternately either side, leaving out spots in the player's <see cref="FireLane" /> and spots the caller can't use.
///     Spots go to members by least total travel (so their ways don't cross) and are kept until the members change, the
///     anchor moves <see cref="Shift" /> or more, the facing turns <see cref="Turn" /> degrees or more, or a kept spot falls in
///     the lane or can no longer be used. Members beyond the spots that can be used get none. Laying out allocates nothing.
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

    private readonly int[] _members = new int[MaxMembers];
    private readonly int[] _ids = new int[MaxMembers];
    private readonly Vector2[] _spots = new Vector2[MaxMembers];
    private readonly Vector2[] _free = new Vector2[MaxMembers];
    private readonly int[] _order = new int[MaxMembers];
    private readonly int[] _best = new int[MaxMembers];
    private readonly int[] _counters = new int[MaxMembers];
    private readonly bool[] _taken = new bool[MaxMembers];
    private int _memberCount;
    private SquadArc _laid;
    private bool _hasLaid;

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
    }

    /// <summary>
    ///     Gives the <paramref name="members" /> (an id and where it is; the first <see cref="MaxMembers" />) spots on the
    ///     <paramref name="arc" />, out of the <paramref name="lane" /> and where <paramref name="usable" /> holds, unless the
    ///     present spots still serve.
    /// </summary>
    public void Lay(SquadArc arc, IReadOnlyList<(int Id, Vector2 Position)> members, FireLane? lane, Func<Vector2, bool> usable)
    {
        var count = Math.Min(members.Count, MaxMembers);
        if (!Stale(arc, members, count, lane, usable))
            return;

        _laid = arc;
        _hasLaid = true;
        _memberCount = count;
        for (var i = 0; i < count; i++)
            _members[i] = members[i].Id;
        var free = Free(arc, count, lane, usable);
        Count = Math.Min(count, free);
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
        if (!_hasLaid || count != _memberCount || Vector2.Distance(arc.Anchor, _laid.Anchor) >= Shift ||
            MathF.Abs(arc.Radius - _laid.Radius) >= Shift || Turned(arc.Facing, _laid.Facing))
            return true;
        for (var i = 0; i < count; i++)
            if (Array.IndexOf(_members, members[i].Id, 0, _memberCount) < 0)
                return true;
        for (var i = 0; i < Count; i++)
            if (lane is { } l && l.Holds(_spots[i]) || !usable(_spots[i]))
                return true;
        return false;
    }

    private static bool Turned(Vector2 facing, Vector2 laid)
    {
        if (facing == Vector2.Zero || laid == Vector2.Zero)
            return facing != laid;
        return Vector2.Dot(Vector2.Normalize(facing), Vector2.Normalize(laid)) <= MathF.Cos(Turn * MathF.PI / 180f);
    }

    // Fills _free with up to count spots of the arc, middle first; returns how many.
    private int Free(SquadArc arc, int count, FireLane? lane, Func<Vector2, bool> usable)
    {
        var facing = arc.Facing == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(arc.Facing);
        var step = 2f * MathF.Asin(Math.Min(1f, arc.Spacing / (2f * arc.Radius)));
        var found = 0;
        for (var k = 0; k < Candidates && found < count; k++)
        {
            var steps = k == 0 ? 0 : k % 2 == 1 ? -(k + 1) / 2 : k / 2;
            var angle = steps * step;
            if (MathF.Abs(angle) > Sweep * MathF.PI / 180f)
                break;
            var (sin, cos) = (MathF.Sin(angle), MathF.Cos(angle));
            var point = arc.Anchor + new Vector2(facing.X * cos - facing.Y * sin, facing.X * sin + facing.Y * cos) * arc.Radius;
            if (lane is { } l && l.Holds(point) || !usable(point))
                continue;
            _free[found++] = point;
        }

        return found;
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

    private float Travel(IReadOnlyList<(int Id, Vector2 Position)> members)
    {
        var travel = 0f;
        for (var i = 0; i < Count; i++)
            travel += Vector2.Distance(members[_order[i]].Position, _free[i]);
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
