using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>What an escorted column tells one of its units to do.</summary>
/// <param name="Destination">The route point the unit drives to.</param>
/// <param name="Throttle">The share of the column's speed it drives at, from 0 (it holds) to 1.</param>
/// <param name="Rescue">True when it is stuck out of the player's way and is to be moved along its way.</param>
/// <param name="Home">True once it is home at the route's end.</param>
public readonly record struct ColumnDrive(Vector2 Destination, float Throttle, bool Rescue, bool Home);

/// <summary>
///     How escorted units drive the map's route as a column (<see cref="EscortTerms.Column" />). The column drives at
///     <see cref="Cruise" /> while the player's unit is within <see cref="Gate" /> of one of its units on their way that isn't
///     stuck (of any while all are) and they come, faster from its contact on (<see cref="ColumnContact" />, <see cref="OnContact" />). Its units keep apart as
///     a convoy's do (<see cref="ColumnSpacing" />), and each holds while the one behind it has more than
///     <see cref="TailGap" /> more of the way left, so the head waits for the tail. One that gets nowhere for
///     <see cref="Patience" /> seconds of driving (<see cref="ColumnStall" />) is passed and waited for no more, and is
///     moved along its way once the player's unit is more than <see cref="EscortStall.PlayerClear" /> from it. A unit is
///     home within <see cref="EscortWalk.HomeRadius" /> of the route's end.
/// </summary>
public sealed class EscortColumn
{
    /// <summary>How near one of the units the player's unit has to be for the column to drive.</summary>
    public const float Gate = 60f;

    /// <summary>How much more of the way the unit behind may have left before the one ahead of it holds.</summary>
    public const float TailGap = 35f;

    /// <summary>The speed the column drives at, in units per second.</summary>
    public const float Cruise = 7f;

    /// <summary>How long a unit drives without getting away before it is stuck, in seconds.</summary>
    public const float Patience = 6f;

    /// <summary>What the column does from its contact on: it drives on, faster.</summary>
    public static readonly ContactReaction OnContact = new(Speed: 1.5);

    private readonly IReadOnlyList<Vector2> _route;
    private readonly RouteProgress[] _progress;
    private readonly ColumnStall[] _stalls;
    private readonly float[] _backOffs;

    /// <summary>
    ///     A column on <paramref name="route" /> (at least one point, from its start) of units at <paramref name="positions" />,
    ///     each of which backs off as far as <paramref name="backOffs" /> says when it is stuck.
    /// </summary>
    public EscortColumn(IReadOnlyList<Vector2> route, IReadOnlyList<Vector2> positions, IReadOnlyList<float> backOffs)
    {
        if (route.Count == 0)
            throw new ArgumentException("A column needs a route.", nameof(route));
        _route = route;
        _backOffs = backOffs.ToArray();
        _stalls = _backOffs.Select(b => new ColumnStall(b, Patience)).ToArray();
        _progress = positions.Select(p =>
        {
            var progress = new RouteProgress(route);
            progress.Join(p);
            return progress;
        }).ToArray();
    }

    /// <summary>The route's end, where the units are home.</summary>
    public Vector2 End => _route[_route.Count - 1];

    /// <summary>True once the column has been in contact (<see cref="ColumnContact" />).</summary>
    public bool InContact { get; private set; }

    /// <summary>The speed the column drives at, in units per second.</summary>
    public float Speed => InContact ? (float)(Cruise * OnContact.Speed) : Cruise;

    /// <summary>The route point the unit at <paramref name="index" /> drives to.</summary>
    public Vector2 Destination(int index) => _progress[index].Destination;

    /// <summary>True while the unit at <paramref name="index" /> is stuck.</summary>
    public bool Stalled(int index) => _stalls[index].Stalled;

    /// <summary>The way the unit at <paramref name="index" />, at <paramref name="position" />, has left to the route's end.</summary>
    public float Remaining(int index, Vector2 position) => _progress[index].Remaining(position);

    /// <summary>
    ///     What each unit does at <paramref name="now" />, given where each is (null for one that is home or lost), what each
    ///     has met, where the player's unit is (null when there is none) and whether they are to come; null for a unit
    ///     that isn't on its way.
    /// </summary>
    public IReadOnlyList<ColumnDrive?> Update(float now, IReadOnlyList<Vector2?> positions, IReadOnlyList<ColumnMeeting> meetings, Vector2? player,
        bool coming)
    {
        if (ColumnContact.MadeBy(meetings) != null)
            InContact = true;

        var onWay = Enumerable.Range(0, positions.Count).Where(i => positions[i] is { } at && !EscortWalk.IsHome(at, End)).ToList();
        foreach (var i in onWay)
            _progress[i].Update(positions[i]!.Value);
        var units = onWay.Select(i => new ColumnUnit(positions[i]!.Value, Remaining(i, positions[i]!.Value), Stalled(i))).ToList();
        var gated = units.Any(u => !u.Stalled) ? units.Where(u => !u.Stalled) : units;
        var drives = coming && player is { } at && gated.Any(u => Vector2.Distance(u.Position, at) <= Gate);
        var spacing = ColumnSpacing.Throttles(units);

        var result = new ColumnDrive?[positions.Count];
        for (var i = 0; i < positions.Count; i++)
            if (positions[i] is { } position && EscortWalk.IsHome(position, End))
                result[i] = new ColumnDrive(End, 0f, false, true);

        for (var u = 0; u < units.Count; u++)
        {
            var i = onWay[u];
            var throttle = drives && !WaitsForTail(units, u) ? spacing[u] : 0f;
            _stalls[i].Update(now, units[u].Position, throttle * Speed);
            var clear = player is not { } p || Vector2.Distance(p, units[u].Position) > EscortStall.PlayerClear;
            result[i] = new ColumnDrive(_progress[i].Destination, throttle, Stalled(i) && clear, false);
        }

        return result;
    }

    /// <summary>Takes the unit at <paramref name="index" /> as moved to <paramref name="position" />: it is watched afresh.</summary>
    public void Rescued(int index, Vector2 position)
    {
        _stalls[index] = new ColumnStall(_backOffs[index], Patience);
        _progress[index].Join(position);
    }

    // A unit that isn't stuck holds while the next unit behind it that isn't stuck has more than TailGap more of the way left.
    private static bool WaitsForTail(IReadOnlyList<ColumnUnit> units, int index)
    {
        var unit = units[index];
        if (unit.Stalled)
            return false;
        var behind = units.Where((other, place) => !other.Stalled && (other.Remaining > unit.Remaining || other.Remaining == unit.Remaining && place > index))
            .Select(other => other.Remaining).DefaultIfEmpty(unit.Remaining).Min();
        return behind - unit.Remaining > TailGap;
    }

    /// <summary>
    ///     The route of a column whose units start near <paramref name="from" />: the longest of the map's escort
    ///     <paramref name="paths" /> with two points or more, from its end nearer to it; empty without one.
    /// </summary>
    public static IReadOnlyList<Vector2> Route(IReadOnlyList<IReadOnlyList<Vector2>> paths, Vector2 from)
    {
        var path = paths.Where(p => p.Count >= 2).OrderByDescending(ConvoyRoute.Length).FirstOrDefault();
        if (path == null)
            return [];
        return Vector2.Distance(path[path.Count - 1], from) < Vector2.Distance(path[0], from) ? path.Reverse().ToList() : path.ToList();
    }

    /// <summary>
    ///     The drop and the extraction of a contract escorting a column on the map's escort <paramref name="paths" />: the
    ///     index among <paramref name="drops" /> of the one nearest an end of the route (<see cref="Route" />), and among
    ///     <paramref name="exits" /> of the one nearest its other end; null without a route, drops or exits.
    /// </summary>
    public static (int Drop, int Exit)? Ends(IReadOnlyList<IReadOnlyList<Vector2>> paths, IReadOnlyList<Vector2> drops, IReadOnlyList<Vector2> exits)
    {
        var path = paths.Where(p => p.Count >= 2).OrderByDescending(ConvoyRoute.Length).FirstOrDefault();
        if (path == null || drops.Count == 0 || exits.Count == 0)
            return null;
        Vector2[] ends = [path[0], path[path.Count - 1]];
        var (drop, start) = Enumerable.Range(0, drops.Count).SelectMany(d => new[] { (Drop: d, End: 0), (Drop: d, End: 1) })
            .OrderBy(c => Vector2.Distance(drops[c.Drop], ends[c.End])).First();
        var end = ends[1 - start];
        return (drop, Enumerable.Range(0, exits.Count).OrderBy(e => Vector2.Distance(exits[e], end)).First());
    }
}
