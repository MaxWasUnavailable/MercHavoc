using System.Linq;
using MercHavoc.Common.Units;
using Pathfinding;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Spots on the loaded scene's ground for what the game mode places (the squad's drop, drop pods, sites, work spots, site
///     turrets, the force's guard posts): on the map, walkable on the scene's A* graph and clear of colliders.
/// </summary>
internal static class GroundSpots
{
    /// <summary>The layers of the map and of both sides' units (Default, the player's side, the enemy side).</summary>
    public const int Blocking = 577;

    /// <summary>How far a spot may lie from the nearest walkable point of the scene's A* graph.</summary>
    public const float WalkableTolerance = 1f;

    /// <summary>True when <paramref name="spot" /> is on the map and walkable on the scene's A* graph, or the scene has none.</summary>
    public static bool Walkable(Vector2 spot)
    {
        if (!MapBounds.Contains(spot))
            return false;
        if (AstarPath.active == null)
            return true;
        var nearest = AstarPath.active.GetNearest(spot, NearestNodeConstraint.Walkable);
        return nearest.node != null && Vector2.Distance(nearest.position, spot) <= WalkableTolerance;
    }

    /// <summary>
    ///     True when units of every size get from one spot to the other: on each of the scene's A* grids, one per unit size,
    ///     the walkable points nearest them lie in one connected part, or the scene has none.
    /// </summary>
    public static bool Joined(Vector2 from, Vector2 to)
    {
        if (AstarPath.active == null)
            return true;
        var graphs = AstarPath.active.data.graphs;
        for (var i = 0; i < graphs.Length; i++)
        {
            if (graphs[i] == null)
                continue;
            var constraint = NearestNodeConstraint.Walkable;
            constraint.graphMask = GraphMask.FromGraphIndex((uint)i);
            var here = AstarPath.active.GetNearest(from, constraint).node;
            var there = AstarPath.active.GetNearest(to, constraint).node;
            if (here == null || there == null || here.Area != there.Area)
                return false;
        }

        return true;
    }

    /// <summary>
    ///     The length of the way on foot from one spot to the other, the longest over the scene's A* grids, one per unit size;
    ///     null when one of them has none.
    /// </summary>
    public static float? Way(Vector2 from, Vector2 to)
    {
        if (AstarPath.active == null)
            return Vector2.Distance(from, to);
        if (!Joined(from, to))
            return null;
        var longest = 0f;
        var graphs = AstarPath.active.data.graphs;
        for (var i = 0; i < graphs.Length; i++)
        {
            if (graphs[i] == null)
                continue;
            var path = ABPath.Construct(from, to);
            path.traversalConstraint.graphMask = GraphMask.FromGraphIndex((uint)i);
            AstarPath.StartPath(path);
            path.BlockUntilCalculated();
            if (path.CompleteState != PathCompleteState.Complete)
                return null;
            longest = Mathf.Max(longest, path.GetTotalLength());
        }

        return longest;
    }

    /// <summary>Where something placed at <paramref name="place" /> stands: on walkable ground of the map near it (<see cref="MapBounds" />).</summary>
    public static Vector2 OnGround(Numerics.Vector2 place)
    {
        if (MapBounds.Current is { } map)
            place = map.Site(place, p => ScenePlaces.ToVector(NearestWalkable(new Vector2(p.X, p.Y))));
        return new Vector2(place.X, place.Y);
    }

    // The walkable point of the scene's A* graph nearest a place, or the place itself without one.
    private static Vector2 NearestWalkable(Vector2 place)
    {
        if (AstarPath.active == null)
            return place;
        var nearest = AstarPath.active.GetNearest(place, NearestNodeConstraint.Walkable);
        return nearest.node == null ? place : (Vector2)nearest.position;
    }

    /// <summary>
    ///     True when <paramref name="spot" /> is walkable and no collider on <paramref name="layers" />, no water and no site gun,
    ///     cold or not, lies within <paramref name="clearance" /> of it.
    /// </summary>
    public static bool Clear(Vector2 spot, float clearance, int layers = Blocking) => Refusal(spot, clearance, layers) == null;

    /// <summary>
    ///     Why <paramref name="spot" /> isn't <see cref="Clear" />: off the map, not walkable, blocked by a collider (named
    ///     without its copy number) or near a site gun; null when it is.
    /// </summary>
    public static string? Refusal(Vector2 spot, float clearance, int layers = Blocking)
    {
        if (!MapBounds.Contains(spot))
            return "off the map";
        if (!Walkable(spot))
            return "not walkable";
        var hit = Physics2D.OverlapCircle(spot, clearance, layers | (1 << MapLayers.Water));
        if (hit != null)
            return $"blocked by {BaseName(hit.name)}";
        return SiteGuns.Spots().All(gun => Vector2.Distance(gun, spot) >= clearance + SiteGuns.BodyRadius) ? null : "near a site gun";
    }

    // A scene object's name without the copy number or clone mark Unity appends.
    private static string BaseName(string name)
    {
        var mark = name.IndexOf(" (", System.StringComparison.Ordinal);
        if (mark < 0)
            mark = name.IndexOf("(Clone)", System.StringComparison.Ordinal);
        return mark < 0 ? name : name.Substring(0, mark);
    }
}
