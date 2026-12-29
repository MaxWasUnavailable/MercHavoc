using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Maps;

/// <summary>
///     The shore of a stretch of water, painted over the water and the ground beside it in square tiles: silt that thins out into
///     the depth, the shadow of the edge on the water, and a damp strip of ground.
/// </summary>
public sealed class WaterShore
{
    /// <summary>The pixels a side of a tile.</summary>
    public const int TilePixels = WaveField.Size;

    /// <summary>The units a side of a tile.</summary>
    public const float TileWidth = WaveField.Width;

    // How far from the edge the shore reaches at most.
    private const float Reach = 12f;

    // Where the light that casts the edge's shadow comes from.
    private static readonly Vector2 ToLight = new(-0.625f, 0.875f);

    private static readonly Vector3 Silt = new(84, 100, 84);
    private static readonly Vector3 Shade = new(4, 8, 12);
    private static readonly Vector3 Damp = new(10, 12, 14);

    private static readonly Lazy<WaveField> Fine = new(() => new WaveField(4, 160, 0.8f, 3, 0, 90));
    private static readonly Lazy<WaveField> Broad = new(() => new WaveField(5, 60, 3, 12, 0, 90));

    private readonly IReadOnlyList<(Vector2 From, Vector2 To)> _edges;

    public WaterShore(MapWater water)
    {
        _edges = water.Points.Select((p, i) => (p, water.Points[(i + 1) % water.Points.Count])).Where(e => e.Item1 != e.Item2).ToList();
    }

    /// <summary>The tiles the shore reaches on a map of the size, each by its column and row from the map's corner.</summary>
    public IEnumerable<(int Column, int Row)> Tiles(int width, int height)
    {
        for (var row = 0; row * TileWidth < height; row++)
            for (var column = 0; column * TileWidth < width; column++)
                if (Near(column, row).Count > 0)
                    yield return (column, row);
    }

    /// <summary>The pixels of a tile (RGBA, 4 bytes each), row by row from its lowest.</summary>
    public byte[] Paint(int column, int row)
    {
        var pixels = new byte[TilePixels * TilePixels * 4];
        var near = Near(column, row);
        var grain = new Random(row * 1000 + column);
        for (var y = 0; y < TilePixels; y++)
        {
            var at = new Vector2(0, row * TileWidth + (y + 0.5f) / WaveField.PerUnit);
            float[] crossings = Crossings(at.Y), above = Crossings(at.Y + ToLight.Y);
            for (var x = 0; x < TilePixels; x++)
            {
                at.X = column * TileWidth + (x + 0.5f) / WaveField.PerUnit;
                var noise = (float)(grain.NextDouble() + grain.NextDouble() - 1) * 2;
                var depth = Depth(near, at, crossings);
                if (Math.Abs(depth) >= Reach)
                    continue;
                var (colour, alpha) = Shore(depth, depth > 0 ? Depth(near, at + ToLight, above) : 0, Fine.Value[x, y], Broad.Value[x, y], noise);
                var i = (y * TilePixels + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = ((byte)colour.X, (byte)colour.Y, (byte)colour.Z, (byte)(alpha * 255));
            }
        }

        return pixels;
    }

    private static (Vector3 Colour, float Alpha) Shore(float depth, float lit, float fine, float broad, float grain)
    {
        if (depth <= 0)
            return (Damp, Clamp(0.26f + 0.07f * grain) * Smooth(-0.9f, 0, depth + 0.05f * fine + 0.12f * broad));
        var paint = (Silt, 0.5f * (1 - Smooth(-0.5f, 8, depth + 0.3f * fine + 1.2f * broad + 0.2f * grain)));
        paint = Over(paint, Shade, 0.78f * (1 - Smooth(-0.6f, 1, lit + 0.08f * fine + 0.14f * broad)));
        return Over(paint, Shade, 0.5f * (1 - Smooth(0, 0.6f, depth + 0.08f * fine)));
    }

    private static (Vector3, float) Over((Vector3 Colour, float Alpha) under, Vector3 colour, float alpha)
    {
        var both = alpha + under.Alpha * (1 - alpha);
        return both <= 0 ? under : ((colour * alpha + under.Colour * (under.Alpha * (1 - alpha))) / both, both);
    }

    // The edges that reach into a tile.
    private IReadOnlyList<(Vector2 From, Vector2 To)> Near(int column, int row)
    {
        Vector2 low = new Vector2(column, row) * TileWidth - new Vector2(Reach), high = new Vector2(column + 1, row + 1) * TileWidth + new Vector2(Reach);
        return _edges.Where(e => Math.Max(e.From.X, e.To.X) > low.X && Math.Min(e.From.X, e.To.X) < high.X && Math.Max(e.From.Y, e.To.Y) > low.Y && Math.Min(e.From.Y, e.To.Y) < high.Y).ToList();
    }

    // Where the edges cross a height.
    private float[] Crossings(float y) =>
        _edges.Where(e => e.From.Y > y != e.To.Y > y).Select(e => e.From.X + (y - e.From.Y) / (e.To.Y - e.From.Y) * (e.To.X - e.From.X)).ToArray();

    // How far a place is from the edge, below 0 on the ground.
    private static float Depth(IReadOnlyList<(Vector2 From, Vector2 To)> edges, Vector2 at, float[] crossings)
    {
        var nearest = Reach * Reach;
        for (var i = 0; i < edges.Count; i++)
        {
            var (from, to) = edges[i];
            var way = to - from;
            nearest = Math.Min(nearest, Vector2.DistanceSquared(at, from + way * Clamp(Vector2.Dot(at - from, way) / way.LengthSquared())));
        }

        var inside = false;
        foreach (var crossing in crossings)
            inside ^= at.X < crossing;
        return inside ? (float)Math.Sqrt(nearest) : -(float)Math.Sqrt(nearest);
    }

    /// <summary>Goes from 0 at <paramref name="from" /> to 1 at <paramref name="to" />, slowly at both ends.</summary>
    public static float Smooth(float from, float to, float value)
    {
        var t = Clamp((value - from) / (to - from));
        return t * t * (3 - 2 * t);
    }

    private static float Clamp(float value) => Math.Max(0, Math.Min(1, value));
}
