using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Which place of its squad's shape each member keeps, and whether the squad files as one, as its rear block does
///     (<see cref="Narrow" />; members of the squad itself each file for themselves, <see cref="NarrowWay" />). Places go to
///     members whenever the members change, the shape changes, or the squad's heading has turned <see cref="Turn" />
///     degrees or more since the last assignment. A way to a place is measured round the room kept from the leader's hull
///     (<see cref="RoundWay" />). Up to <see cref="Exhaustive" /> members take, of all orders whose longest way is within
///     <see cref="Gain" /> of the least, the one with the least total travel, so on a turn they keep their order round the
///     leader and none goes round it past the others; larger squads swap pairs while a swap shortens their two ways by more
///     than <see cref="Gain" />. The present places stay while they are within <see cref="Gain" /> of the best. The squad
///     files for <see cref="FileTime" /> seconds after a member last found its slot out of reach.
/// </summary>
public sealed class SquadSlots
{
    /// <summary>The turn of the leader's heading that has the members take places afresh, in degrees.</summary>
    public const float Turn = 30f;

    /// <summary>The least that new places must shorten the members' ways by.</summary>
    public const float Gain = 1f;

    /// <summary>How long the squad files after a member last found its slot out of reach, in seconds.</summary>
    public const float FileTime = 1.5f;

    /// <summary>The most members whose every order is weighed.</summary>
    public const int Exhaustive = 6;

    private const int MaxRounds = 50;

    private List<int> _members = [];
    private Vector2 _heading;
    private float _narrowAt = float.NegativeInfinity;

    /// <summary>True while the squad files: each member keeps a place in a column behind the leader, not a slot of the arc.</summary>
    public bool Files { get; private set; }

    /// <summary>The place the member <paramref name="id" /> keeps, from 0; -1 for one that has none.</summary>
    public int PlaceOf(int id) => _members.IndexOf(id);

    /// <summary>Records that a member found its slot out of reach at <paramref name="time" />, so that the squad files.</summary>
    public void Narrow(float time) => _narrowAt = time;

    /// <summary>
    ///     Gives the <paramref name="members" /> (an id and where it is) the places 0 to their count less one at
    ///     <paramref name="time" />, the leader at <paramref name="leader" /> heading along <paramref name="heading" />, with
    ///     <paramref name="room" /> kept from its centre: <paramref name="place" /> says where a place is, for the arc or for
    ///     the column.
    /// </summary>
    public void Assign(float time, IReadOnlyList<(int Id, Vector2 Position)> members, Vector2 heading, Vector2 leader, float room,
        Func<int, bool, Vector2> place)
    {
        var files = time - _narrowAt < FileTime;
        if (!Same(members) || files != Files || Turned(heading))
            Reassign(members, heading, leader, room, place, files);
    }

    private void Reassign(IReadOnlyList<(int Id, Vector2 Position)> members, Vector2 heading, Vector2 leader, float room, Func<int, bool, Vector2> place,
        bool files)
    {
        var ids = members.Select(member => member.Id).ToList();

        _members = _members.Where(ids.Contains).Concat(ids.Where(id => !_members.Contains(id))).ToList();
        _heading = heading;
        Files = files;
        var at = members.ToDictionary(member => member.Id, member => member.Position);
        var places = Enumerable.Range(0, _members.Count).Select(i => place(i, files)).ToArray();
        Func<Vector2, Vector2, float> way = (from, to) => RoundWay.Length(from, to, leader, room);
        if (_members.Count <= Exhaustive)
            Best(at, places, way);
        else
            for (var round = 0; round < MaxRounds && Swap(at, places, way); round++)
            {
            }
    }

    // Takes, of the orders whose longest way is within Gain of the least longest way, the one with the least total travel,
    // unless the present one is among them and travels no more than Gain over it.
    private void Best(Dictionary<int, Vector2> at, Vector2[] places, Func<Vector2, Vector2, float> way)
    {
        (float Longest, float Total) Measure(IReadOnlyList<int> order)
        {
            var ways = order.Select((id, i) => way(at[id], places[i])).ToList();
            return (ways.Max(), ways.Sum());
        }

        var orders = Orders(_members).Select(order => (Order: order, Ways: Measure(order))).ToList();
        var shortest = orders.Min(order => order.Ways.Longest);
        var eligible = orders.Where(order => order.Ways.Longest <= shortest + Gain).ToList();
        var best = eligible.OrderBy(order => order.Ways.Total).First();
        var present = Measure(_members);
        if (present.Longest > shortest + Gain || present.Total > best.Ways.Total + Gain)
            _members = best.Order;
    }

    private static IEnumerable<List<int>> Orders(List<int> ids)
    {
        if (ids.Count <= 1)
        {
            yield return ids.ToList();
            yield break;
        }

        foreach (var first in ids)
        foreach (var rest in Orders(ids.Where(id => id != first).ToList()))
            yield return [first, ..rest];
    }

    // Swaps the first pair whose swap shortens their ways by more than Gain; false for none.
    private bool Swap(Dictionary<int, Vector2> at, Vector2[] places, Func<Vector2, Vector2, float> way)
    {
        for (var i = 0; i < _members.Count; i++)
        for (var j = i + 1; j < _members.Count; j++)
        {
            var (a, b) = (at[_members[i]], at[_members[j]]);
            var kept = way(a, places[i]) + way(b, places[j]);
            var swapped = way(a, places[j]) + way(b, places[i]);
            if (swapped >= kept - Gain)
                continue;
            (_members[i], _members[j]) = (_members[j], _members[i]);
            return true;
        }

        return false;
    }

    private bool Same(IReadOnlyList<(int Id, Vector2 Position)> members)
    {
        if (members.Count != _members.Count)
            return false;
        for (var i = 0; i < members.Count; i++)
            if (!_members.Contains(members[i].Id))
                return false;
        return true;
    }

    private bool Turned(Vector2 heading)
    {
        if (heading == Vector2.Zero || _heading == Vector2.Zero)
            return heading != _heading;
        var cos = Vector2.Dot(Vector2.Normalize(heading), Vector2.Normalize(_heading));
        return cos <= MathF.Cos(Turn * MathF.PI / 180f);
    }
}
