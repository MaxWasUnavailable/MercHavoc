using System.Collections.Generic;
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
        if (vehicle == null || vehicle.IsDestroyed)
            return null;
        var from = vehicle.Position;
        var points = Between(vehicle, from, destination);
        if (points.Count == 0)
            return null;
        foreach (var point in points.Where(point => Vector2.Distance(point, from) >= distance))
            return point;
        return points[points.Count - 1];
    }

    /// <summary>
    ///     The points of the way from <paramref name="from" /> to <paramref name="to" /> on the grid <paramref name="vehicle" />
    ///     paths on; empty when there is none. The path is found at once.
    /// </summary>
    public static IReadOnlyList<Vector2> Between(AiVehicle vehicle, Vector2 from, Vector2 to)
    {
        if (AstarPath.active == null)
            return [];
        var path = ABPath.Construct(from, to);
        path.traversalConstraint.graphMask = vehicle.Navigation.Mask;
        AstarPath.StartPath(path);
        path.BlockUntilCalculated();
        return path.error ? [] : path.vectorPath.Select(p => (Vector2)p).ToList();
    }
}
