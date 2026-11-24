using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>Picks a spot for a vehicle near a point: the rings of candidates around it, walked in order.</summary>
public static class FreeSpots
{
    private const int Rings = 4;
    private const int Steps = 8;
    private const float RingWidth = 8f;
    private const float Turn = 0.4f;
    private const float FallbackDistance = 10f;

    /// <summary>
    ///     The first candidate around <paramref name="center" /> that is <paramref name="clear" /> and
    ///     <paramref name="placeable" />; failing that the first that is clear; failing that a point beside the centre.
    /// </summary>
    public static Vector2 Near(Vector2 center, Func<Vector2, bool> clear, Func<Vector2, bool> placeable)
    {
        Vector2? firstClear = null;
        foreach (var spot in Candidates(center))
        {
            if (!clear(spot))
                continue;
            if (placeable(spot))
                return spot;
            firstClear ??= spot;
        }

        return firstClear ?? center + Vector2.UnitX * FallbackDistance;
    }

    private static IEnumerable<Vector2> Candidates(Vector2 center)
    {
        for (var ring = 1; ring <= Rings; ring++)
        for (var step = 0; step < Steps; step++)
        {
            var angle = step * MathF.PI / 4f + ring * Turn;
            yield return center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (RingWidth * ring);
        }
    }
}
