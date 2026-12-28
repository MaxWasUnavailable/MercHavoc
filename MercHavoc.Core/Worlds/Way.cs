using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Worlds;

/// <summary>A way over the strategic map from one sector to another.</summary>
public sealed class Way
{
    private readonly IReadOnlyList<Stretch> _stretches;

    /// <summary>A way through <paramref name="sectors" /> over <paramref name="stretches" />, each from where the one before ends.</summary>
    internal Way(IReadOnlyList<Sector> sectors, IReadOnlyList<Stretch> stretches)
    {
        _stretches = stretches;
        Sectors = sectors;
        Days = stretches.Sum(s => s.Days);
        Points = stretches.Take(1).SelectMany(s => s.Points).Concat(stretches.Skip(1).SelectMany(s => s.Points.Skip(1))).ToList();
        Marks = Enumerable.Range(1, Days).Select(day => At(day)).ToList();
    }

    /// <summary>The sectors it passes, from the first to the last; one for a way within a sector.</summary>
    public IReadOnlyList<Sector> Sectors { get; }

    /// <summary>The days it takes; 0 within a sector.</summary>
    public int Days { get; }

    /// <summary>The line it follows, from its start to its end.</summary>
    public IReadOnlyList<MapPoint> Points { get; }

    /// <summary>Where each of its days ends, from the first to the last, which ends where the way does.</summary>
    public IReadOnlyList<MapPoint> Marks { get; }

    /// <summary>
    ///     Where it has got to after <paramref name="days" />, a part of a day included: each leg is travelled evenly. At its
    ///     start before the first day, at its end after the last.
    /// </summary>
    public MapPoint At(double days)
    {
        if (days <= 0)
            return Points[0];
        foreach (var stretch in _stretches)
        {
            if (days < stretch.Days)
                return Along(stretch.Points, days / stretch.Days);
            days -= stretch.Days;
        }

        return Points[Points.Count - 1];
    }

    // The point at a share of a line's length.
    private static MapPoint Along(IReadOnlyList<MapPoint> line, double share)
    {
        var left = share * Enumerable.Range(1, line.Count - 1).Sum(i => line[i - 1].DistanceTo(line[i]));
        for (var i = 1; i < line.Count; i++)
        {
            var length = line[i - 1].DistanceTo(line[i]);
            if (left < length)
                return new MapPoint(line[i - 1].X + (line[i].X - line[i - 1].X) * left / length, line[i - 1].Y + (line[i].Y - line[i - 1].Y) * left / length);
            left -= length;
        }

        return line[line.Count - 1];
    }

    /// <summary>A part of a way travelled evenly.</summary>
    /// <param name="Points">Its line, both ends included.</param>
    /// <param name="Days">The days it takes.</param>
    internal sealed record Stretch(IReadOnlyList<MapPoint> Points, int Days);
}
