using Pathfinding;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Spots on the loaded scene's ground for what the game mode places (the squad's drop, drop pods, site turrets, the
///     force's guard posts): on the map, walkable on the scene's A* graph and clear of colliders.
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
    ///     True when <paramref name="spot" /> is walkable and no collider on <paramref name="layers" /> lies within
    ///     <paramref name="clearance" /> of it.
    /// </summary>
    public static bool Clear(Vector2 spot, float clearance, int layers = Blocking) =>
        Walkable(spot) && Physics2D.OverlapCircle(spot, clearance, layers) == null;
}
