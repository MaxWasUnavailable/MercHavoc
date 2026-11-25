using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The route a contract force's convoy drives (<see cref="ForceOrder.Convoy" />): map points from its start to its end,
///     where a convoy unit escapes.
/// </summary>
public static class ConvoyRoute
{
    /// <summary>How far apart the ends of a route and of its second way are at least, and a unit that takes it from its end.</summary>
    public const float MinApart = 175f;

    /// <summary>How far an edge point is at least from a route whose second way ends there, so it isn't on the route's own way.</summary>
    public const float MinAside = 100f;

    // How far apart two ways that start together start at most.
    private const float Together = 40f;

    /// <summary>
    ///     The route on a map with the escort paths <paramref name="paths" /> (each in its driving order) and the edge points
    ///     <paramref name="edges" /> (spawn points), with the player's unit at <paramref name="player" />. The longest escort
    ///     path with two points or more, driven from its end farther from the player's unit; without one, the two edge
    ///     points farthest apart among those at least <see cref="SpawnSites.MinPlayerDistance" /> from the player's unit
    ///     (among all when fewer than two are), from the one farther from it. Empty when no two distinct points are found.
    /// </summary>
    public static IReadOnlyList<Vector2> Plan(IReadOnlyList<IReadOnlyList<Vector2>> paths, IReadOnlyList<Vector2> edges, Vector2? player)
    {
        var path = paths.Where(p => p.Count >= 2).OrderByDescending(Length).FirstOrDefault();
        if (path != null)
            return FromFarther(path, player);

        var away = player is { } from ? edges.Where(e => Vector2.Distance(e, from) >= SpawnSites.MinPlayerDistance).ToList() : edges.ToList();
        var candidates = away.Count >= 2 ? away : edges.ToList();
        var pair = candidates.SelectMany((a, i) => candidates.Skip(i + 1).Select(b => (A: a, B: b)))
            .OrderByDescending(p => Vector2.Distance(p.A, p.B)).FirstOrDefault();
        return pair == default || pair.A == pair.B ? [] : FromFarther([pair.A, pair.B], player);
    }

    /// <summary>
    ///     The second way of a column on <paramref name="route" /> that a unit at <paramref name="from" /> can take
    ///     (<see cref="CanTake" />), ending <see cref="MinApart" /> or more from the route's end: another of the map's escort
    ///     <paramref name="paths" /> that starts where the route does, the longest; else to the edge point of
    ///     <paramref name="edges" /> farthest from the route, at least <see cref="MinAside" /> and <see cref="MinApart" /> from
    ///     its start; else back to the route's start. Empty when there is none.
    /// </summary>
    public static IReadOnlyList<Vector2> SecondWay(IReadOnlyList<Vector2> route, IReadOnlyList<IReadOnlyList<Vector2>> paths, IReadOnlyList<Vector2> edges,
        Vector2 from)
    {
        if (route.Count == 0)
            return [];
        var start = route[0];
        var end = route[route.Count - 1];
        bool Apart(Vector2 point) => Vector2.Distance(from, point) >= MinApart && Vector2.Distance(end, point) >= MinApart;

        var fork = paths.Where(p => p.Count >= 2).SelectMany(p => new[] { p, p.Reverse().ToList() })
            .Where(p => Vector2.Distance(p[0], start) <= Together && Apart(p[p.Count - 1]))
            .OrderByDescending(Length).FirstOrDefault();
        if (fork != null)
            return fork;

        var aside = edges.Where(e => Apart(e) && Vector2.Distance(e, start) >= MinApart && DistanceTo(route, e) >= MinAside).ToList();
        if (aside.Count > 0)
            return [aside.OrderByDescending(e => DistanceTo(route, e)).First()];
        return Apart(start) ? [start] : [];
    }

    /// <summary>True when a unit at <paramref name="position" /> has <see cref="MinApart" /> or more to the end of <paramref name="way" />.</summary>
    public static bool CanTake(IReadOnlyList<Vector2> way, Vector2 position) => way.Count > 0 && Vector2.Distance(way[way.Count - 1], position) >= MinApart;

    // The distance from a point to the nearest place on the route.
    private static float DistanceTo(IReadOnlyList<Vector2> route, Vector2 point) =>
        route.Zip(route.Skip(1), (a, b) => Vector2.Distance(point, Vector2.Lerp(a, b, Along(point, a, b)))).DefaultIfEmpty(Vector2.Distance(point, route[0])).Min();

    /// <summary>How far along the leg from <paramref name="start" /> to <paramref name="end" /> the place nearest to <paramref name="position" /> is, from 0 to 1.</summary>
    internal static float Along(Vector2 position, Vector2 start, Vector2 end)
    {
        var leg = end - start;
        return leg == Vector2.Zero ? 0f : Math.Clamp(Vector2.Dot(position - start, leg) / leg.LengthSquared(), 0f, 1f);
    }

    /// <summary>The length of the route through <paramref name="points" />.</summary>
    public static float Length(IReadOnlyList<Vector2> points) => points.Zip(points.Skip(1), Vector2.Distance).Sum();

    private static IReadOnlyList<Vector2> FromFarther(IReadOnlyList<Vector2> points, Vector2? player) =>
        player is { } at && Vector2.Distance(points[0], at) < Vector2.Distance(points[points.Count - 1], at) ? points.Reverse().ToList() : points.ToList();
}

/// <summary>A convoy unit's way along its route (<see cref="ConvoyRoute" />), point by point, until it arrives at the end.</summary>
/// <param name="route">The route's points, from its start; at least one.</param>
/// <param name="reach">How close a unit has to come to a point to have reached it.</param>
public sealed class RouteProgress(IReadOnlyList<Vector2> route, float reach = RouteProgress.DefaultReach)
{
    /// <summary>How close a unit comes to a route point to have reached it, when nothing else is given.</summary>
    public const float DefaultReach = 15f;

    /// <summary>How close to the route's end a unit has arrived when it can't get any closer.</summary>
    public const float EndReach = 40f;

    private int _next;

    /// <summary>The point the unit drives to.</summary>
    public Vector2 Destination => route[_next];

    /// <summary>The route's last point.</summary>
    public Vector2 End => route[route.Count - 1];

    /// <summary>True once the unit has reached the route's last point.</summary>
    public bool Arrived { get; private set; }

    /// <summary>Moves on to the next point when the unit, at <paramref name="position" />, has reached the one it drives to.</summary>
    public void Update(Vector2 position)
    {
        if (Arrived || Vector2.Distance(position, Destination) > reach)
            return;
        if (_next == route.Count - 1)
            Arrived = true;
        else
            _next++;
    }

    /// <summary>
    ///     Leaves out the points behind the unit, at <paramref name="position" />: it joins the leg of the route it is nearest
    ///     to, at that leg's end once it is past its start.
    /// </summary>
    public void Join(Vector2 position)
    {
        if (_next >= route.Count - 1)
            return;
        var (leg, along) = Enumerable.Range(_next, route.Count - 1 - _next)
            .Select(i => (Leg: i, Along: ConvoyRoute.Along(position, route[i], route[i + 1])))
            .OrderBy(l => Vector2.Distance(position, Vector2.Lerp(route[l.Leg], route[l.Leg + 1], l.Along)))
            .First();
        _next = along > 0f ? leg + 1 : leg;
    }

    /// <summary>
    ///     Gives up on the point the unit, at <paramref name="position" />, can't get to: it drives to the next one, or has
    ///     arrived when that is the last and no further than <see cref="EndReach" />.
    /// </summary>
    public void GiveUp(Vector2 position)
    {
        if (_next < route.Count - 1)
            _next++;
        else if (Vector2.Distance(position, Destination) <= EndReach)
            Arrived = true;
    }

    /// <summary>The way a unit at <paramref name="position" /> has left to the route's end, straight from point to point.</summary>
    public float Remaining(Vector2 position) => Vector2.Distance(position, Destination) + ConvoyRoute.Length(route.Skip(_next).ToList());
}
