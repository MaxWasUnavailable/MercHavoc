using System;
using System.Collections.Generic;

namespace MercHavoc.Core.Contracts;

/// <summary>An edge of the screen.</summary>
public enum ScreenSide
{
    /// <summary>The top edge.</summary>
    Top,

    /// <summary>The bottom edge.</summary>
    Bottom,

    /// <summary>The left edge.</summary>
    Left,

    /// <summary>The right edge.</summary>
    Right
}

/// <summary>
///     Where a place off the screen is shown at the screen's edge: on the edge's line <see cref="Of" />'s inset within the
///     screen, on the way from the screen's centre to the place, with the edge it is on. In pixels from the screen's top left.
/// </summary>
public readonly record struct EdgePin(double X, double Y, ScreenSide Side)
{
    /// <summary>
    ///     The pin of the point (<paramref name="x" />, <paramref name="y" />) on a screen <paramref name="width" /> by
    ///     <paramref name="height" />, <paramref name="inset" /> within its edges; null while the point is on the screen.
    /// </summary>
    public static EdgePin? Of(double width, double height, double inset, double x, double y)
    {
        if (x >= 0 && x <= width && y >= 0 && y <= height)
            return null;

        double centreX = width / 2, centreY = height / 2;
        double dx = x - centreX, dy = y - centreY;
        var toSide = dx == 0 ? double.MaxValue : (centreX - inset) / Math.Abs(dx);
        var toTopOrBottom = dy == 0 ? double.MaxValue : (centreY - inset) / Math.Abs(dy);
        if (toSide <= toTopOrBottom)
            return new EdgePin(centreX + dx * toSide, centreY + dy * toSide, dx > 0 ? ScreenSide.Right : ScreenSide.Left);
        return new EdgePin(centreX + dx * toTopOrBottom, centreY + dy * toTopOrBottom, dy > 0 ? ScreenSide.Bottom : ScreenSide.Top);
    }

    /// <summary>
    ///     The pin moved along its edge, by the least it takes, until <paramref name="footprint" /> (the box its mark takes,
    ///     from the pin) overlaps none of <paramref name="panels" />, staying <paramref name="inset" /> within the ends of the
    ///     edge of a screen <paramref name="width" /> by <paramref name="height" />; the pin as it is where it overlaps none
    ///     or no place along the edge is clear.
    /// </summary>
    public EdgePin ClearOf(IReadOnlyList<ScreenBox> panels, ScreenBox footprint, double width, double height, double inset)
    {
        var along = Side is ScreenSide.Top or ScreenSide.Bottom;
        var at = along ? X : Y;
        if (Clear(at, panels, footprint))
            return this;

        var end = (along ? width : height) - inset;
        double before = along ? footprint.X : footprint.Y, after = along ? footprint.Right : footprint.Bottom;
        var best = at;
        var nearest = double.MaxValue;
        for (var i = 0; i < panels.Count; i++)
        {
            var panel = panels[i];
            // Just before the panel, then just past it.
            for (var side = 0; side < 2; side++)
            {
                var candidate = side == 0 ? (along ? panel.X : panel.Y) - after : (along ? panel.Right : panel.Bottom) - before;
                var distance = Math.Abs(candidate - at);
                if (candidate < inset || candidate > end || distance >= nearest || !Clear(candidate, panels, footprint))
                    continue;
                best = candidate;
                nearest = distance;
            }
        }

        return along ? this with { X = best } : this with { Y = best };
    }

    // Whether the footprint, with the pin at `at` along its edge, overlaps none of the panels.
    private bool Clear(double at, IReadOnlyList<ScreenBox> panels, ScreenBox footprint)
    {
        var placed = Side is ScreenSide.Top or ScreenSide.Bottom
            ? footprint with { X = footprint.X + at, Y = footprint.Y + Y }
            : footprint with { X = footprint.X + X, Y = footprint.Y + at };
        for (var i = 0; i < panels.Count; i++)
            if (placed.Overlaps(panels[i]))
                return false;
        return true;
    }
}
