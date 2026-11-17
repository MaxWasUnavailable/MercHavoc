using System;
using System.Linq;

namespace MercHavoc.Damage.Core;

/// <summary>
///     Tints a chassis picture by section: the light line-art pixels in each section's area, and the hull's elsewhere,
///     take the colour of its shade, keeping their brightness and alpha; the dark fill and transparent pixels stay, so
///     the picture keeps its look. Optionally crosses out each destroyed section.
/// </summary>
public static class PictureTint
{
    /// <summary>The colour that crosses out a destroyed section.</summary>
    public static readonly (byte R, byte G, byte B) CrossColor = (255, 96, 72);

    // Pixels at least this bright are line art; the game's pictures draw light lines on a dark or transparent ground.
    private const double LineBrightness = 100;

    // A line at this brightness takes its shade's colour as it is; darker ones a darker colour.
    private const double FullBrightness = 230;

    /// <summary>The colour a part's line art takes in <paramref name="shade" />.</summary>
    public static (byte R, byte G, byte B) LineColor(DamageShade shade) => shade switch
    {
        DamageShade.Destroyed => (226, 64, 48),
        DamageShade.Damaged => (230, 172, 40),
        _ => (122, 190, 110)
    };

    /// <summary>
    ///     A tinted copy of <paramref name="pixels" />: RGBA32 pixels of a picture of the mask's size, row by row from the
    ///     bottom, as a texture holds them. With <paramref name="cross" />, each destroyed section gets an X over the
    ///     middle of its area.
    /// </summary>
    public static byte[] Tint(byte[] pixels, PictureMask mask, PictureShades shades, bool cross)
    {
        int width = mask.Width, height = mask.Height;
        if (pixels.Length != width * height * 4)
            throw new ArgumentException($"Expected {width}x{height} RGBA32 pixels, got {pixels.Length} bytes", nameof(pixels));

        var tinted = (byte[])pixels.Clone();
        for (var row = 0; row < height; row++)
        for (var x = 0; x < width; x++)
        {
            var i = (row * width + x) * 4;
            if (tinted[i + 3] == 0)
                continue;
            var brightness = 0.3 * tinted[i] + 0.59 * tinted[i + 1] + 0.11 * tinted[i + 2];
            if (brightness < LineBrightness)
                continue;
            var color = LineColor(shades.Of(mask.SectionAt(x, height - 1 - row)));
            var k = Math.Min(1, brightness / FullBrightness);
            tinted[i] = (byte)Math.Round(color.R * k);
            tinted[i + 1] = (byte)Math.Round(color.G * k);
            tinted[i + 2] = (byte)Math.Round(color.B * k);
        }

        if (cross)
            foreach (var section in mask.Sections.Where(s => shades.Of(s.Section) == DamageShade.Destroyed))
                Cross(tinted, width, height, section);
        return tinted;
    }

    /// <summary>True if any pixel of the RGBA32 <paramref name="pixels" /> is not fully transparent.</summary>
    public static bool HasVisiblePixels(byte[] pixels)
    {
        for (var i = 3; i < pixels.Length; i += 4)
            if (pixels[i] != 0)
                return true;
        return false;
    }

    // An X in a square at the middle of the section's bounds, as large as their shorter side.
    private static void Cross(byte[] pixels, int width, int height, SectionArea section)
    {
        var left = section.Areas.Min(a => a.Left) * width;
        var right = section.Areas.Max(a => a.Right) * width;
        var top = section.Areas.Min(a => a.Top) * height;
        var bottom = section.Areas.Max(a => a.Bottom) * height;
        var side = Math.Min(right - left, bottom - top);
        double x0 = (left + right - side) / 2, y0 = (top + bottom - side) / 2;
        var thickness = Math.Max(1, (int)Math.Round(side / 24));
        var steps = (int)Math.Ceiling(side * 2);
        for (var s = 0; s <= steps; s++)
        {
            var t = (double)s / steps;
            Stamp(pixels, width, height, x0 + t * (side - 1), y0 + t * (side - 1), thickness);
            Stamp(pixels, width, height, x0 + (1 - t) * (side - 1), y0 + t * (side - 1), thickness);
        }
    }

    private static void Stamp(byte[] pixels, int width, int height, double x, double yFromTop, int thickness)
    {
        var cx = (int)Math.Round(x);
        var cy = (int)Math.Round(yFromTop);
        for (var dy = 0; dy < thickness; dy++)
        for (var dx = 0; dx < thickness; dx++)
        {
            int px = cx + dx - thickness / 2, py = cy + dy - thickness / 2;
            if (px < 0 || py < 0 || px >= width || py >= height)
                continue;
            var i = ((height - 1 - py) * width + px) * 4;
            (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (CrossColor.R, CrossColor.G, CrossColor.B, 255);
        }
    }
}
