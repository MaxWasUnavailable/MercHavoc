using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>A vehicle of a squad's rear block as the block's layout sees it: where it is, its place and its hull's reach.</summary>
public readonly record struct RearVehicle(int Id, Vector2 Position, Vector2 Place, float Reach);

/// <summary>
///     The squad's leader as the rear block sees it: where it is, the way it heads, whether it moves, and the room kept
///     from its hull (its reach and margin).
/// </summary>
public readonly record struct RearLeader(Vector2 Position, Vector2 Heading, bool Moves, float Room);

/// <summary>
///     Where a vehicle of the rear block goes: <see cref="Point" />, or nowhere while it stands (null); <see cref="Halted" />
///     while it halts behind the engaging squad, <see cref="Aside" /> while it keeps off the track of the leader coming at it,
///     and then <see cref="Retreat" />, on along the leader's way, for when no way leads beside the track.
/// </summary>
public readonly record struct RearGoal(Vector2? Point, bool Halted, bool Aside, Vector2? Retreat = null);

/// <summary>
///     Where the vehicles of a squad's rear block go (<see cref="SquadRear" /> lays their places). Each takes its place, except:
///     <list type="bullet">
///         <item>
///             while the leader moves at it, a vehicle ahead of the leader within <see cref="Leash" />, or alongside its hull,
///             keeps off its track: within the clearance (the leader's room, its own reach and <see cref="GiveWay.Margin" />) it
///             moves the room beyond it beside the track, or where no way leads there and it is ahead, a spacing on along the
///             leader's way; within a spacing more it stands until the leader has passed;
///         </item>
///         <item>
///             while the squad engages, a vehicle halts where it is while its place lies nearer the threat than it stands, unless
///             it is farther than <see cref="Leash" /> from the leader: then it moves up to its place until it is within
///             <see cref="Rejoin" /> of the leader again;
///         </item>
///         <item>
///             the block keeps out of the player's fire lane as a whole: each point in the lane (widened by the vehicle's reach
///             and <see cref="GiveWay.Margin" />) moves out beside it with room to spare, nearest the edge first, and on outward by the spacing while another
///             vehicle's point lies within the spacing of it.
///         </item>
///     </list>
/// </summary>
public sealed class RearBlock
{
    /// <summary>How far from the leader a halted vehicle stands at most before it moves up again.</summary>
    public const float Leash = 40f;

    /// <summary>How near the leader a vehicle that moved up comes before it halts again.</summary>
    public const float Rejoin = 28f;

    private readonly HashSet<int> _closing = [];
    private readonly Dictionary<int, RearGoal> _goals = [];
    private readonly List<(int Index, float Depth)> _inLane = [];
    private Vector2[] _points = [];
    private bool[] _settled = [];

    /// <summary>Where the vehicle <paramref name="id" /> goes; its own place unknown, it stands.</summary>
    public RearGoal GoalOf(int id) => _goals.TryGetValue(id, out var goal) ? goal : default;

    /// <summary>
    ///     Lays the goals of the <paramref name="vehicles" /> behind the <paramref name="leader" />, while the squad engages the
    ///     <paramref name="threat" /> out of the player's fire <paramref name="lane" />, cleared points <paramref name="room" />
    ///     beyond its edge and <paramref name="spacing" /> apart, and points making way the room beyond the clearance.
    /// </summary>
    public void Lay(IReadOnlyList<RearVehicle> vehicles, RearLeader leader, Vector2? threat, FireLane? lane, float spacing, float room)
    {
        _goals.Clear();
        if (threat == null)
            _closing.Clear();
        foreach (var vehicle in vehicles)
            _goals[vehicle.Id] = Goal(vehicle, leader, threat, spacing, room);
        if (lane is { } l)
            Clear(vehicles, l, spacing, room);
    }

    private RearGoal Goal(RearVehicle vehicle, RearLeader leader, Vector2? threat, float spacing, float room)
    {
        if (leader.Moves && MakeWay(vehicle, leader, spacing, room) is { } aside)
            return aside;
        if (threat is not { } at)
            return new RearGoal(vehicle.Place, false, false);

        var fromLeader = Vector2.Distance(vehicle.Position, leader.Position);
        if (fromLeader > Leash)
            _closing.Add(vehicle.Id);
        else if (fromLeader <= Rejoin)
            _closing.Remove(vehicle.Id);
        var halts = !_closing.Contains(vehicle.Id) && Vector2.Distance(vehicle.Place, at) < Vector2.Distance(vehicle.Position, at);
        return halts ? new RearGoal(null, true, false) : new RearGoal(vehicle.Place, false, false);
    }

    // For a vehicle ahead of the leader within the leash, or alongside its hull, and within the clearance and a spacing of
    // its track: the point the room beyond the clearance beside the track and, ahead of the leader, a spacing on along its
    // way; standing beyond the clearance. Null for any other.
    private static RearGoal? MakeWay(RearVehicle vehicle, RearLeader leader, float spacing, float room)
    {
        if (leader.Heading == Vector2.Zero)
            return null;
        var ahead = Vector2.Normalize(leader.Heading);
        var from = vehicle.Position - leader.Position;
        var along = Vector2.Dot(from, ahead);
        var left = new Vector2(-ahead.Y, ahead.X);
        var across = Vector2.Dot(from, left);
        var clearance = leader.Room + vehicle.Reach + GiveWay.Margin;
        if (along <= -leader.Room || along > Leash || MathF.Abs(across) >= clearance + spacing)
            return null;
        if (MathF.Abs(across) >= clearance)
            return new RearGoal(null, false, true);
        var side = across >= 0f ? 1f : -1f;
        return new RearGoal(leader.Position + ahead * along + left * side * (clearance + room), false, true,
            along > 0f ? vehicle.Position + ahead * spacing : null);
    }

    private void Clear(IReadOnlyList<RearVehicle> vehicles, FireLane lane, float spacing, float room)
    {
        var count = vehicles.Count;
        if (_points.Length < count)
        {
            _points = new Vector2[count];
            _settled = new bool[count];
        }

        _inLane.Clear();
        for (var i = 0; i < count; i++)
        {
            var vehicle = vehicles[i];
            _points[i] = _goals[vehicle.Id].Point ?? vehicle.Position;
            var widened = Widened(lane, vehicle);
            _settled[i] = !widened.Holds(_points[i]);
            if (!_settled[i])
                _inLane.Add((i, Vector2.Distance(widened.Clear(_points[i], 0f), _points[i])));
        }

        _inLane.Sort((a, b) => a.Depth.CompareTo(b.Depth));
        foreach (var (i, _) in _inLane)
        {
            var vehicle = vehicles[i];
            var point = Widened(lane, vehicle).Clear(_points[i], room);
            var outward = Vector2.Normalize(point - _points[i]);
            for (var step = 0; step < count && Crowded(point, i, count, spacing); step++)
                point += outward * spacing;
            _points[i] = point;
            _settled[i] = true;
            var goal = _goals[vehicle.Id];
            _goals[vehicle.Id] = goal with { Point = point };
        }
    }

    private bool Crowded(Vector2 point, int index, int count, float spacing)
    {
        for (var j = 0; j < count; j++)
            if (j != index && _settled[j] && Vector2.Distance(_points[j], point) < spacing)
                return true;
        return false;
    }

    private static FireLane Widened(FireLane lane, RearVehicle vehicle) => lane with { Width = lane.Width + vehicle.Reach + GiveWay.Margin };
}
