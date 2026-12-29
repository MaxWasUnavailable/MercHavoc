using System;
using System.Collections.Generic;

namespace MercHavoc.Core.Contracts;

/// <summary>A box on the screen, in pixels from its top left.</summary>
public readonly record struct ScreenBox(double X, double Y, double Width, double Height)
{
    /// <summary>The right edge.</summary>
    public double Right => X + Width;

    /// <summary>The bottom edge.</summary>
    public double Bottom => Y + Height;

    /// <summary>Whether the two boxes share an area; boxes that only touch don't.</summary>
    public bool Overlaps(ScreenBox other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    /// <summary>Whether the point is in the box.</summary>
    public bool Contains(double x, double y) => x >= X && x < Right && y >= Y && y < Bottom;

    /// <summary>The smallest box holding both.</summary>
    public ScreenBox Union(ScreenBox other)
    {
        double x = Math.Min(X, other.X), y = Math.Min(Y, other.Y);
        return new ScreenBox(x, y, Math.Max(Right, other.Right) - x, Math.Max(Bottom, other.Bottom) - y);
    }

    /// <summary>
    ///     The box moved down past each of <paramref name="keepOut" /> it overlaps, to <paramref name="gap" /> below it, until
    ///     it overlaps none.
    /// </summary>
    public ScreenBox Below(IReadOnlyList<ScreenBox> keepOut, double gap)
    {
        var box = this;
        for (var moved = true; moved;)
        {
            moved = false;
            for (var i = 0; i < keepOut.Count; i++)
            {
                if (!box.Overlaps(keepOut[i]))
                    continue;
                box = box with { Y = keepOut[i].Bottom + gap };
                moved = true;
            }
        }

        return box;
    }

    /// <summary>The box moved by the least that puts it on a screen <paramref name="width" /> by <paramref name="height" />.</summary>
    public ScreenBox Inside(double width, double height) =>
        this with { X = Math.Max(0, Math.Min(X, width - Width)), Y = Math.Max(0, Math.Min(Y, height - Height)) };
}
