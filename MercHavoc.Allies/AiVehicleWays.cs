using System.Linq;
using Pathfinding;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>Places along an AI vehicle's way over the grid it paths on.</summary>
public static class AiVehicleWays
{
    /// <summary>
    ///     The first point of <paramref name="vehicle" />'s way to <paramref name="destination" />, on the grid it paths on,
    ///     that is <paramref name="distance" /> or more from it, else the way's end; null when there is no way. The path is
    ///     found at once.
    /// </summary>
    public static Vector2? Along(AiVehicle vehicle, Vector2 destination, float distance)
    {
        if (AstarPath.active == null || vehicle == null || vehicle.IsDestroyed)
            return null;
        var from = vehicle.Position;
        var path = ABPath.Construct(from, destination);
        path.traversalConstraint.graphMask = vehicle.Navigation.Mask;
        AstarPath.StartPath(path);
        path.BlockUntilCalculated();
        if (path.error || path.vectorPath.Count == 0)
            return null;
        var points = path.vectorPath.Select(p => (Vector2)p).ToList();
        foreach (var point in points.Where(point => Vector2.Distance(point, from) >= distance))
            return point;
        return points[points.Count - 1];
    }
}
