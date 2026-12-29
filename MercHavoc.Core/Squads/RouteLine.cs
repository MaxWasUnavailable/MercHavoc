using System;
using System.Collections.Generic;
using System.Numerics;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Squads;

/// <summary>A unit's way as a line on the tac map.</summary>
public static class RouteLine
{
    /// <summary>Takes the points out of <paramref name="way" /> that lie within <paramref name="tolerance" /> of the line without them.</summary>
    public static void Simplify(List<Vector2> way, float tolerance)
    {
        var kept = 0;
        for (var from = 0; from < way.Count;)
        {
            way[kept++] = way[from];
            var next = from + 1;
            while (next + 1 < way.Count && IsStraight(way, from, next + 1, tolerance))
                next++;
            from = next;
        }

        way.RemoveRange(kept, way.Count - kept);
    }

    /// <summary>
    ///     Adds the dashes along <paramref name="way" /> to <paramref name="into" />, each up to <paramref name="dash" /> long and
    ///     <paramref name="gap" /> apart; the first <paramref name="start" /> and the last <paramref name="end" /> of the way have
    ///     none. Where they lie depends only on the line they are on, so they stay as the way's start moves on, and those of two
    ///     ways along the same line fall on each other.
    /// </summary>
    public static void Dashes(IReadOnlyList<Vector2> way, float dash, float gap, float start, float end, List<(Vector2 From, Vector2 To)> into)
    {
        var last = -end;
        for (var i = 1; i < way.Count; i++)
            last += Vector2.Distance(way[i - 1], way[i]);

        // How far along the way the leg starts.
        var before = 0f;
        for (var i = 1; i < way.Count; i++)
        {
            var (from, along) = (way[i - 1], way[i] - way[i - 1]);
            var leg = along.Length();
            var (near, far) = (Math.Max(start - before, 0f), Math.Min(last - before, leg));
            before += leg;
            if (far <= near)
                continue;
            along /= leg;
            Leg(from + along * near, from + along * far, dash, dash + gap, into);
        }
    }

    // The dashes of a leg start at whole periods along its line, counted the same whichever way it goes.
    private static void Leg(Vector2 from, Vector2 to, float dash, float period, List<(Vector2 From, Vector2 To)> into)
    {
        if (to.X < from.X || (to.X == from.X && to.Y < from.Y))
            (from, to) = (to, from);
        var along = Vector2.Normalize(to - from);
        var (first, last) = (Vector2.Dot(from, along), Vector2.Dot(to, along));
        for (var at = (float)Math.Floor(first / period) * period; at < last; at += period)
        {
            var (near, far) = (Math.Max(at, first), Math.Min(at + dash, last));
            if (far > near)
                into.Add((from + along * (near - first), from + along * (far - first)));
        }
    }

    private static bool IsStraight(List<Vector2> way, int from, int to, float tolerance)
    {
        for (var i = from + 1; i < to; i++)
            if (Distance(way[i], way[from], way[to]) > tolerance)
                return false;
        return true;
    }

    private static float Distance(Vector2 point, Vector2 from, Vector2 to)
    {
        var way = to - from;
        var part = way.LengthSquared() <= 0f ? 0f : Math.Max(0f, Math.Min(1f, Vector2.Dot(point - from, way) / way.LengthSquared()));
        return Vector2.Distance(point, from + way * part);
    }
}

/// <summary>Where the labels of marks on the tac map go.</summary>
public static class MarkLabels
{
    /// <summary>
    ///     The box of a label <paramref name="width" /> by <paramref name="height" /> at a corner of the mark round
    ///     (<paramref name="x" />, <paramref name="y" />), <paramref name="radius" /> from it: the first of up right, up left, down
    ///     right and down left that is clear of <paramref name="taken" />, or up right if none is.
    /// </summary>
    public static ScreenBox Place(double x, double y, double radius, double width, double height, IReadOnlyList<ScreenBox> taken)
    {
        double right = x + radius, left = x - radius - width, up = y - height;
        ReadOnlySpan<ScreenBox> corners = [new(right, up, width, height), new(left, up, width, height), new(right, y, width, height), new(left, y, width, height)];
        foreach (var corner in corners)
            if (IsClear(corner, taken))
                return corner;
        return corners[0];
    }

    private static bool IsClear(ScreenBox box, IReadOnlyList<ScreenBox> taken)
    {
        for (var i = 0; i < taken.Count; i++)
            if (box.Overlaps(taken[i]))
                return false;
        return true;
    }
}
