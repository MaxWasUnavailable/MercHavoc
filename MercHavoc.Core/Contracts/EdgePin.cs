using System;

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
}
