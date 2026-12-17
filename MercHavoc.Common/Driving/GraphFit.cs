using System.Collections.Generic;

namespace MercHavoc.Common.Driving;

/// <summary>Picks the pathfinding graph whose clearance from obstacles fits a vehicle, as the game's units each path on the graph of their size.</summary>
public static class GraphFit
{
    /// <summary>
    ///     The index of the graph with the smallest clearance that is at least <paramref name="radius" />, or of the one
    ///     with the largest clearance if none is; null if no graph has a known clearance. <paramref name="clearances" />
    ///     holds each graph's clearance, null where it isn't known.
    /// </summary>
    public static int? Pick(IReadOnlyList<float?> clearances, float radius)
    {
        int? fitting = null;
        int? largest = null;
        for (var i = 0; i < clearances.Count; i++)
        {
            if (clearances[i] is not { } clearance)
                continue;
            if (largest == null || clearance > clearances[largest.Value])
                largest = i;
            if (clearance >= radius && (fitting == null || clearance < clearances[fitting.Value]))
                fitting = i;
        }

        return fitting ?? largest;
    }

    /// <summary>
    ///     The index of the graph with the smallest clearance larger than that of graph <paramref name="index" />, or null if
    ///     none is larger.
    /// </summary>
    public static int? Wider(IReadOnlyList<float?> clearances, int index)
    {
        var current = clearances[index] ?? float.PositiveInfinity;
        int? wider = null;
        for (var i = 0; i < clearances.Count; i++)
            if (clearances[i] is { } clearance && clearance > current && (wider == null || clearance < clearances[wider.Value]))
                wider = i;
        return wider;
    }
}
