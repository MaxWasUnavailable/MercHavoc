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
    ///     Where it has got to after <paramref name="days" />, a part of a day included. The days of a leg over land are equally
    ///     long, those over water end evenly between the two shores. At its start before the first day, at its end after the
    ///     last. A way within a sector takes no days, so it is at its end.
    /// </summary>
    public MapPoint At(double days)
    {
        if (Days == 0)
            return Points[Points.Count - 1];
        if (days <= 0)
            return Points[0];
        foreach (var stretch in _stretches)
        {
            if (days < stretch.Days)
                return Along(stretch.Points, stretch.Travelled(days));
            days -= stretch.Days;
        }

        return Points[Points.Count - 1];
    }

    /// <summary>The sector it has got to after <paramref name="days" /> whole days: the last one it reached.</summary>
    public Sector SectorAt(int days)
    {
        var reached = 0;
        while (reached < Sectors.Count - 1 && days >= _stretches[reached].Days)
            days -= _stretches[reached++].Days;
        return Sectors[reached];
    }

    /// <summary>
    ///     True when it is on a leg over water after <paramref name="days" /> whole days. At either end of the leg it is on the
    ///     shore.
    /// </summary>
    public bool IsOnWater(int days)
    {
        foreach (var stretch in _stretches)
        {
            if (days < stretch.Days)
                return stretch.Water && days > 0;
            days -= stretch.Days;
        }

        return false;
    }

    /// <summary>
    ///     The line behind and the line ahead after <paramref name="days" />, a part of a day included; both have the point
    ///     <see cref="At" /> it.
    /// </summary>
    public (IReadOnlyList<MapPoint> Behind, IReadOnlyList<MapPoint> Ahead) Split(double days)
    {
        var at = At(days);
        var behind = 0.0;
        foreach (var stretch in _stretches)
        {
            behind += stretch.Travelled(days);
            days -= stretch.Days;
        }

        var passed = 1;
        for (var length = Points[0].DistanceTo(Points[1]); passed < Points.Count - 1 && length <= behind; passed++)
            length += Points[passed].DistanceTo(Points[passed + 1]);
        return (Points.Take(passed).Append(at).ToList(), Points.Skip(passed).Prepend(at).ToList());
    }

    private static double Length(IReadOnlyList<MapPoint> line) => Enumerable.Range(1, line.Count - 1).Sum(i => line[i - 1].DistanceTo(line[i]));

    // The point a length from a line's start.
    private static MapPoint Along(IReadOnlyList<MapPoint> line, double left)
    {
        for (var i = 1; i < line.Count; i++)
        {
            var length = line[i - 1].DistanceTo(line[i]);
            if (left < length)
                return new MapPoint(line[i - 1].X + (line[i].X - line[i - 1].X) * left / length, line[i - 1].Y + (line[i].Y - line[i - 1].Y) * left / length);
            left -= length;
        }

        return line[line.Count - 1];
    }

    /// <summary>A part of a way: a leg, or the way within a sector.</summary>
    /// <param name="Points">Its line, both ends included.</param>
    /// <param name="Days">The days it takes.</param>
    /// <param name="Shores">For one over water, how far from its start the water begins and ends; null over land.</param>
    internal sealed record Stretch(IReadOnlyList<MapPoint> Points, int Days, (double Near, double Far)? Shores = null)
    {
        /// <summary>True when it leads over water.</summary>
        public bool Water => Shores != null;

        /// <summary>
        ///     A stretch over water along <paramref name="points" />, whose second and last but one are the shores; its ends are
        ///     the shores when it has no others.
        /// </summary>
        public static Stretch OverWater(IReadOnlyList<MapPoint> points, int days)
        {
            var length = Length(points);
            return new Stretch(points, days, points.Count < 3
                ? (0, length)
                : (points[0].DistanceTo(points[1]), length - points[points.Count - 2].DistanceTo(points[points.Count - 1])));
        }

        /// <summary>The length of it travelled after <paramref name="days" />, a part of a day included: none before the first, all of it after the last.</summary>
        public double Travelled(double days)
        {
            if (days >= Days)
                return Length(Points);
            if (days <= 0)
                return 0;
            var day = (int)days;
            var from = DayEnd(day);
            return from + (days - day) * (DayEnd(day + 1) - from);
        }

        // How far from its start a day ends. One that leaves its line for a place can be shorter than the way to the far shore.
        private double DayEnd(int day)
        {
            var length = Length(Points);
            if (day == 0 || day == Days)
                return day == 0 ? 0 : length;
            var share = (double)day / Days;
            return Shores is { } shores ? Math.Min(length, shores.Near + share * (shores.Far - shores.Near)) : share * length;
        }

        /// <summary>The stretch to <paramref name="place" /> in place of its end: it leaves its line at the point nearest to it.</summary>
        public Stretch LeavingFor(MapPoint place)
        {
            var (at, leaves) = Enumerable.Range(1, Points.Count - 1).Select(i => (Index: i, Point: Nearest(Points[i - 1], Points[i], place)))
                .OrderBy(found => found.Point.DistanceTo(place)).First();
            var line = Points.Take(at).ToList();
            foreach (var point in new[] { leaves, place })
            {
                if (point != line[line.Count - 1] && (point != Points[Points.Count - 1] || point == place))
                    line.Add(point);
            }

            return this with { Points = line };
        }

        // The point of the line from one point to another that is nearest to a third.
        private static MapPoint Nearest(MapPoint from, MapPoint to, MapPoint place)
        {
            var (x, y) = (to.X - from.X, to.Y - from.Y);
            var length = x * x + y * y;
            var share = length == 0 ? 0 : ((place.X - from.X) * x + (place.Y - from.Y) * y) / length;
            return share <= 0 ? from : share >= 1 ? to : new MapPoint(from.X + x * share, from.Y + y * share);
        }
    }
}
