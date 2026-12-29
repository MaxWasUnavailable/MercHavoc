using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>A point on the strategic map, in the map's own units.</summary>
public readonly record struct MapPoint(double X, double Y)
{
    /// <summary>The distance to <paramref name="other" />.</summary>
    public double DistanceTo(MapPoint other) => Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));
}

/// <summary>A rectangle on the strategic map, such as a sector's label.</summary>
/// <param name="Min">The bottom-left corner.</param>
/// <param name="Max">The top-right corner.</param>
public sealed record MapArea(MapPoint Min, MapPoint Max)
{
    /// <summary>The middle of the area.</summary>
    public MapPoint Center => new((Min.X + Max.X) / 2, (Min.Y + Max.Y) / 2);

    /// <summary>The area <paramref name="width" /> by <paramref name="height" /> around <paramref name="center" />.</summary>
    public static MapArea Around(MapPoint center, double width, double height) =>
        new(new MapPoint(center.X - width / 2, center.Y - height / 2), new MapPoint(center.X + width / 2, center.Y + height / 2));

    /// <summary>How much of this area <paramref name="other" /> covers, in square units.</summary>
    public double Shared(MapArea other) =>
        Math.Max(0, Math.Min(Max.X, other.Max.X) - Math.Max(Min.X, other.Min.X)) * Math.Max(0, Math.Min(Max.Y, other.Max.Y) - Math.Max(Min.Y, other.Min.Y));

    /// <summary>Whether this area lies within <paramref name="other" />.</summary>
    public bool IsWithin(MapArea other) => Min.X >= other.Min.X && Min.Y >= other.Min.Y && Max.X <= other.Max.X && Max.Y <= other.Max.Y;
}

/// <summary>Where the boxes of the contract board stand on the strategic map: a pin over a contract's place, a day beside the way there.</summary>
public static class ContractMap
{
    // The gap between a box and the point it belongs to: the usual one of a pin, what each try adds to it, and a day's,
    // which grows by itself.
    private const double PinGap = 20;
    private const double GapStep = 6;
    private const int GapSteps = 12;
    private const double DayGap = 8;
    private const int DayGaps = 4;

    // Half the side of the square around a pin's point that the boxes keep clear of.
    private const double PointSize = 14;

    // Where along a pin's width its point may be, and the units of gap that moving there from the middle is worth.
    private static readonly double[] Shares = [0.5, 0.4, 0.6, 0.3, 0.7, 0.2, 0.8, 0.1, 0.9];
    private const double ShareCost = 40;

    /// <summary>
    ///     The boxes of the pins at <paramref name="points" />, each as wide as its entry of <paramref name="widths" /> and
    ///     <paramref name="height" /> high, in their order: above its point, or moved along, up or below it as little as it
    ///     takes to lie within <paramref name="bounds" /> and clear of the <paramref name="blocked" /> areas, the points and
    ///     the boxes before it. Without a free place it takes the one that covers least.
    /// </summary>
    public static IReadOnlyList<MapArea> Pins(IReadOnlyList<MapPoint> points, IReadOnlyList<double> widths, double height,
        IReadOnlyList<MapArea> blocked, MapArea bounds)
    {
        var taken = blocked.Concat(points.Select(point => MapArea.Around(point, PointSize, PointSize))).ToList();
        var boxes = new List<MapArea>();
        for (var i = 0; i < points.Count; i++)
        {
            var box = Best(OverPoint(points[i], widths[i], height, bounds), taken, bounds);
            boxes.Add(box);
            taken.Add(box);
        }

        return boxes;
    }

    /// <summary>
    ///     The box of a day's mark at <paramref name="point" />, <paramref name="width" /> by <paramref name="height" />: on it,
    ///     unless it is the <paramref name="end" /> of the way, or else beside, above or below it, moved within
    ///     <paramref name="bounds" /> and clear of the <paramref name="blocked" /> areas.
    /// </summary>
    public static MapArea Day(MapPoint point, bool end, double width, double height, IReadOnlyList<MapArea> blocked, MapArea bounds)
    {
        var around =
            from gaps in Enumerable.Range(1, DayGaps)
            let across = width / 2 + gaps * DayGap
            let up = height / 2 + gaps * DayGap
            from offset in new MapPoint[] { new(across, 0), new(-across, 0), new(0, up), new(0, -up), new(across, up), new(-across, up), new(across, -up), new(-across, -up) }
            select Inside(new MapPoint(point.X + offset.X, point.Y + offset.Y), width, height, bounds);
        return Best(end ? around : around.Prepend(Inside(point, width, height, bounds)), blocked, bounds);
    }

    // The box around the point, moved as little as it takes to lie within the bounds.
    private static MapArea Inside(MapPoint center, double width, double height, MapArea bounds) =>
        MapArea.Around(new MapPoint(Math.Max(bounds.Min.X + width / 2, Math.Min(bounds.Max.X - width / 2, center.X)),
            Math.Max(bounds.Min.Y + height / 2, Math.Min(bounds.Max.Y - height / 2, center.Y))), width, height);

    // The places for a pin's box above and below its point, the nearest to the usual one first, none past the sides of the bounds.
    private static IEnumerable<MapArea> OverPoint(MapPoint point, double width, double height, MapArea bounds) =>
        from step in Enumerable.Range(0, GapSteps)
        from below in new[] { false, true }
        from share in Shares
        let gap = PinGap + step * GapStep
        orderby step * GapStep + (below ? PinGap : 0) + Math.Abs(share - 0.5) * ShareCost
        let center = Math.Max(bounds.Min.X + width / 2, Math.Min(bounds.Max.X - width / 2, point.X + (0.5 - share) * width))
        select MapArea.Around(new MapPoint(center, point.Y + (below ? -1 : 1) * (gap + height / 2)), width, height);

    // The first candidate that covers nothing, else the first of those that cover least.
    private static MapArea Best(IEnumerable<MapArea> candidates, IReadOnlyList<MapArea> blocked, MapArea bounds)
    {
        var all = candidates.ToList();
        var within = all.Where(c => c.IsWithin(bounds)).ToList();
        return (within.Count > 0 ? within : all).OrderBy(c => blocked.Sum(c.Shared)).First();
    }
}
