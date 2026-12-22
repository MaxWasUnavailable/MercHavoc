using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>The ground of a mission map: what its camera shows. The pathfinding reaches beyond it.</summary>
/// <param name="Min">The bottom-left corner.</param>
/// <param name="Max">The top-right corner.</param>
public readonly record struct MapExtent(Vector2 Min, Vector2 Max)
{
    /// <summary>How far from the map's edge the walkable ground for a site is looked for.</summary>
    public const float SiteMargin = 10f;

    private const float SiteStep = 5f;

    /// <summary>The centre of the map.</summary>
    public Vector2 Centre => (Min + Max) / 2;

    /// <summary>True when <paramref name="spot" /> lies on the map.</summary>
    public bool Contains(Vector2 spot) => spot.X >= Min.X && spot.X <= Max.X && spot.Y >= Min.Y && spot.Y <= Max.Y;

    /// <summary>The point nearest <paramref name="spot" /> that lies on the map, <paramref name="margin" /> or more from its edge.</summary>
    public Vector2 Clamp(Vector2 spot, float margin) => Vector2.Clamp(spot, Min + new Vector2(margin), Max - new Vector2(margin));

    /// <summary>Points <paramref name="step" /> apart over the map, <paramref name="margin" /> or more from its edge.</summary>
    public IReadOnlyList<Vector2> Grid(float step, float margin)
    {
        var points = new List<Vector2>();
        for (var x = Min.X + margin; x <= Max.X - margin; x += step)
        for (var y = Min.Y + margin; y <= Max.Y - margin; y += step)
            points.Add(new Vector2(x, y));
        return points;
    }

    /// <summary>
    ///     Where a site for <paramref name="place" /> stands: the walkable point nearest the place, which is taken
    ///     <see cref="SiteMargin" /> inside the edge, or, when that point lies beyond the edge, nearest the first point on the
    ///     way to the map's centre whose own doesn't. <paramref name="walkable" /> gives the walkable point nearest a point.
    /// </summary>
    public Vector2 Site(Vector2 place, Func<Vector2, Vector2> walkable)
    {
        var from = Clamp(place, SiteMargin);
        var way = Centre - from;
        for (var step = 0f; step <= way.Length(); step += SiteStep)
        {
            var spot = walkable(step == 0f ? from : from + Vector2.Normalize(way) * step);
            if (Contains(spot))
                return spot;
        }

        return from;
    }
}
