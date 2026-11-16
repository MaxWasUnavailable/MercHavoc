using System;

namespace MercHavoc.Damage.Core;

/// <summary>How large a chassis picture is drawn in a box.</summary>
public static class PictureFit
{
    /// <summary>
    ///     The size to draw a <paramref name="pictureWidth" /> by <paramref name="pictureHeight" /> picture at, before it is
    ///     turned a quarter turn to face up (the pictures face right), so that it fills as much of a
    ///     <paramref name="boxWidth" /> by <paramref name="boxHeight" /> box as its shape allows.
    /// </summary>
    public static (double Width, double Height) FacingUp(double boxWidth, double boxHeight, double pictureWidth, double pictureHeight)
    {
        if (pictureWidth <= 0 || pictureHeight <= 0)
            return (0, 0);
        var scale = Math.Min(boxWidth / pictureHeight, boxHeight / pictureWidth);
        return (pictureWidth * scale, pictureHeight * scale);
    }
}
