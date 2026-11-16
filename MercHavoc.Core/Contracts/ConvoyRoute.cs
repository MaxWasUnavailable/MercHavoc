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

    private int _next;

    /// <summary>The point the unit drives to.</summary>
    public Vector2 Destination => route[_next];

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
}
