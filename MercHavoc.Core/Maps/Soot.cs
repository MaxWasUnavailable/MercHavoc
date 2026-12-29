using System;

namespace MercHavoc.Core.Maps;

/// <summary>
///     Burns the picture of a unit's part: soot in patches, scorched paint and rust between them, holes burnt through and
///     chipped edges, a pixel of the picture at a time. The same picture and seed burn the same way.
/// </summary>
public static class Soot
{
    // The pixels across a patch of soot, and across the spots in it.
    private const float Patch = 11f;
    private const float Spot = 3.2f;

    // The colour of a hole, and what scorched paint and soot keep of the picture's own.
    private static readonly (float R, float G, float B) Hole = (9, 7, 7), Scorched = (0.92f, 0.72f, 0.58f), Black = (0.34f, 0.31f, 0.3f);

    // The rust and the ash on them, which keep dark paint from going black.
    private static readonly (float R, float G, float B) Rust = (30, 16, 9), Ash = (36, 32, 30);

    // Darker pixels are the picture's outlines.
    private const float Outline = 20f;

    /// <summary>
    ///     A burnt copy of <paramref name="rgba" />, <paramref name="width" /> by <paramref name="height" /> pixels in rows of RGBA
    ///     bytes, burnt from 0 (as it was) to 1 by <paramref name="burn" />.
    /// </summary>
    public static byte[] Burn(byte[] rgba, int width, int height, float burn, int seed)
    {
        var burnt = (byte[])rgba.Clone();
        if (burn <= 0)
            return burnt;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var i = (y * width + x) * 4;
            if (rgba[i + 3] == 0)
                continue;
            float patch = Noise(x / Patch, y / Patch, seed), spot = Noise(x / Spot, y / Spot, seed + 1);
            if (spot > 1.02f - 0.3f * burn && IsEdge(rgba, width, height, x, y))
            {
                burnt[i + 3] = 0;
                continue;
            }

            var soot = Step(0.36f, 0.62f, 0.72f * patch + 0.28f * spot);
            var hole = 0.55f * patch + 0.45f * spot > 1 - 0.3f * burn;
            var grain = 0.86f + 0.14f * Random(x, y, seed + 2);
            var grey = 0.3f * rgba[i] + 0.59f * rgba[i + 1] + 0.11f * rgba[i + 2];
            if (grey < Outline)
                continue;
            burnt[i] = Channel(rgba[i], Hole.R, Scorched.R, Black.R, Rust.R, Ash.R);
            burnt[i + 1] = Channel(rgba[i + 1], Hole.G, Scorched.G, Black.G, Rust.G, Ash.G);
            burnt[i + 2] = Channel(rgba[i + 2], Hole.B, Scorched.B, Black.B, Rust.B, Ash.B);

            byte Channel(byte own, float holed, float scorched, float black, float rust, float ash)
            {
                var faded = own + (grey - own) * 0.65f;
                // The lighter the paint, the less rust and ash show on it.
                var dust = (rust + (ash - rust) * soot) * (1 - own / 255f);
                var to = hole ? holed : (faded * (scorched + (black - scorched) * soot) + dust) * grain;
                return (byte)Math.Min(255, own + (to - own) * burn);
            }
        }

        return burnt;
    }

    private static bool IsEdge(byte[] rgba, int width, int height, int x, int y) =>
        IsClear(rgba, width, height, x - 1, y) || IsClear(rgba, width, height, x + 1, y) || IsClear(rgba, width, height, x, y - 1) || IsClear(rgba, width, height, x, y + 1);

    private static bool IsClear(byte[] rgba, int width, int height, int x, int y) =>
        x < 0 || y < 0 || x >= width || y >= height || rgba[(y * width + x) * 4 + 3] == 0;

    private static float Step(float from, float to, float value)
    {
        var t = Math.Min(1, Math.Max(0, (value - from) / (to - from)));
        return t * t * (3 - 2 * t);
    }

    // Smooth noise from 0 to 1 between random values at whole coordinates.
    private static float Noise(float x, float y, int seed)
    {
        int left = (int)Math.Floor(x), low = (int)Math.Floor(y);
        float across = Step(0, 1, x - left), up = Step(0, 1, y - low);
        float bottom = Random(left, low, seed) * (1 - across) + Random(left + 1, low, seed) * across;
        float top = Random(left, low + 1, seed) * (1 - across) + Random(left + 1, low + 1, seed) * across;
        return bottom * (1 - up) + top * up;
    }

    private static float Random(int x, int y, int seed)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }
    }
}
