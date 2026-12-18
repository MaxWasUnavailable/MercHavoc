using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Which place of its squad's shape each member keeps, and whether the squad keeps its arc or files. Places go to
///     members by least total travel: whenever the members change, the shape changes, or the leader's heading has turned
///     <see cref="Turn" /> degrees or more since the last assignment, pairs of members swap places while a swap shortens
///     their two ways by more than <see cref="Gain" />, so no two members' straight ways to their places cross. The squad files
///     for <see cref="FileTime" /> seconds after a member last found its slot out of reach.
/// </summary>
public sealed class SquadSlots
{
    /// <summary>The turn of the leader's heading that has the members take places afresh, in degrees.</summary>
    public const float Turn = 30f;

    /// <summary>The least that a swap of two members' places must shorten their ways by.</summary>
    public const float Gain = 1f;

    /// <summary>How long the squad files after a member last found its slot out of reach, in seconds.</summary>
    public const float FileTime = 1.5f;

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
    ///     <paramref name="time" />, the leader heading along <paramref name="heading" />: <paramref name="place" /> says
    ///     where a place is, for the arc or for the column.
    /// </summary>
    public void Assign(float time, IReadOnlyList<(int Id, Vector2 Position)> members, Vector2 heading, Func<int, bool, Vector2> place)
    {
        var files = time - _narrowAt < FileTime;
        var ids = members.Select(member => member.Id).ToList();
        var same = ids.Count == _members.Count && ids.All(_members.Contains);
        if (same && files == Files && !Turned(heading))
            return;

        _members = _members.Where(ids.Contains).Concat(ids.Where(id => !_members.Contains(id))).ToList();
        _heading = heading;
        Files = files;
        var at = members.ToDictionary(member => member.Id, member => member.Position);
        var places = Enumerable.Range(0, _members.Count).Select(i => place(i, files)).ToArray();
        for (var round = 0; round < MaxRounds && Swap(at, places); round++)
        {
        }
    }

    // Swaps the first pair whose swap shortens their ways by more than Gain; false for none.
    private bool Swap(Dictionary<int, Vector2> at, Vector2[] places)
    {
        for (var i = 0; i < _members.Count; i++)
        for (var j = i + 1; j < _members.Count; j++)
        {
            var (a, b) = (at[_members[i]], at[_members[j]]);
            var kept = Vector2.Distance(a, places[i]) + Vector2.Distance(b, places[j]);
            var swapped = Vector2.Distance(a, places[j]) + Vector2.Distance(b, places[i]);
            if (swapped >= kept - Gain)
                continue;
            (_members[i], _members[j]) = (_members[j], _members[i]);
            return true;
        }

        return false;
    }

    private bool Turned(Vector2 heading)
    {
        if (heading == Vector2.Zero || _heading == Vector2.Zero)
            return heading != _heading;
        var cos = Vector2.Dot(Vector2.Normalize(heading), Vector2.Normalize(_heading));
        return cos <= MathF.Cos(Turn * MathF.PI / 180f);
    }
}
