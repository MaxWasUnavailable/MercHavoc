using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Maps;

/// <summary>
///     The picture of a layout (<see cref="MapLayout" />) for the tac map and the contract board, a pixel a unit: ground, roads,
///     floors, water, and what is solid.
/// </summary>
public static class MapPicture
{
    // How wide a line that is a road is shown, on each side of its points.
    private const float RoadReach = 4f;

    // The step between the points of a shape that are drawn, under a pixel at every angle.
    private const float Step = 0.5f;

    /// <summary>The width of an emplacement (<see cref="MapLayout.Guns" />).</summary>
    public const float GunSize = 5f;

    private static readonly (byte R, byte G, byte B) Floor = (128, 120, 112);
    private static readonly (byte R, byte G, byte B) Solid = (38, 34, 34);
    private static readonly (byte R, byte G, byte B) Rock = (12, 10, 10);
    private static readonly (byte R, byte G, byte B) Water = (42, 74, 96);

    /// <summary>
    ///     The pixels of <paramref name="layout" /> on <paramref name="shell" />, with wrecks of <paramref name="units" />, as RGBA
    ///     bytes, in rows from the bottom left.
    /// </summary>
    public static byte[] Draw(MapLayout layout, MapShell shell, IReadOnlyDictionary<string, MapUnit> units)
    {
        var picture = new Canvas(layout.Width, layout.Height);
        picture.Fill(Parse(layout.Ground));
        var road = Parse(layout.Road);
        foreach (var line in layout.Lines.Where(l => l.Road))
            picture.Line(line.Points, RoadReach, road);
        foreach (var piece in layout.Pieces)
            if (shell.Roads.TryGetValue(piece.Name, out var size))
                picture.Box(piece, size[0], size[1], road);

        foreach (var paving in layout.Buildings.Where(b => b.Template == MapShell.Ground))
            if (paving.Tiles().Any(shell.RoadTiles.Contains))
                picture.Paint(paving, "floor", road);
        foreach (var building in layout.Buildings.Where(b => b.Template != MapShell.Ground))
            picture.Paint(building, "floor", Floor);
        foreach (var water in layout.Water)
            picture.Polygon(water.Points, Water);
        foreach (var building in layout.Buildings)
        {
            picture.Paint(building, "wall", Solid);
            picture.Paint(building, "window", Solid);
        }

        foreach (var piece in layout.Pieces)
            if (shell.Pieces.TryGetValue(piece.Name, out var size) && size.Count >= 2)
                picture.Box(piece, size[0] * piece.Scale, size[1] * piece.Scale, Solid, size.Count > 2 ? size[2] * piece.Scale : 0);
        foreach (var gun in layout.Guns)
            picture.Box(gun, GunSize, GunSize, Solid);
        foreach (var wreck in layout.Wrecks)
            picture.Box(wreck, units[wreck.Unit].Size[0], units[wreck.Unit].Size[1], Solid);
        foreach (var rock in layout.Rocks)
            picture.Polygon(rock.Points, Rock);
        return picture.Pixels;
    }

    private static (byte, byte, byte) Parse(string colour)
    {
        byte Channel(int i) => byte.Parse(colour.Substring(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (Channel(1), Channel(3), Channel(5));
    }

    private sealed class Canvas(int width, int height)
    {
        public byte[] Pixels { get; } = new byte[width * height * 4];

        public void Fill((byte R, byte G, byte B) colour)
        {
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                Set(x, y, colour);
        }

        public void Box(MapPlace place, float w, float h, (byte, byte, byte) colour, float opening = 0) =>
            Cells(w, h, (x, y) =>
            {
                if (Math.Abs(x - w / 2) >= opening / 2)
                    Set(place.Place(new Vector2(x - w / 2, y - h / 2)), colour);
            });

        public void Paint(MapBuilding building, string kind, (byte, byte, byte) colour)
        {
            var size = building.Extent();
            Cells(size.X, size.Y, (x, y) =>
            {
                if (building.Tile(kind, x, y) != null)
                    Set(building.Place(new Vector2(x, y) - size / 2), colour);
            });
        }

        public void Line(IReadOnlyList<Vector2> points, float reach, (byte, byte, byte) colour)
        {
            foreach (var (from, to) in points.Zip(points.Skip(1), (a, b) => (a, b)))
                for (var d = 0f; d <= Vector2.Distance(from, to); d += 1)
                {
                    var at = from + Vector2.Normalize(to - from) * d;
                    Cells(2 * reach, 2 * reach, (x, y) =>
                    {
                        var off = new Vector2(x - reach, y - reach);
                        if (off.Length() <= reach)
                            Set(at + off, colour);
                    });
                }
        }

        // The pixels whose middle the outline goes round, by its edges crossed on the way from the left.
        public void Polygon(IReadOnlyList<Vector2> outline, (byte, byte, byte) colour)
        {
            for (var y = 0; y < height; y++)
            {
                var row = y + 0.5f;
                var crossings = outline.Select((a, i) => (A: a, B: outline[(i + 1) % outline.Count])).Where(e => e.A.Y > row != e.B.Y > row)
                    .Select(e => e.A.X + (row - e.A.Y) / (e.B.Y - e.A.Y) * (e.B.X - e.A.X)).OrderBy(x => x).ToList();
                for (var i = 0; i + 1 < crossings.Count; i += 2)
                    for (var x = Math.Max(0, (int)Math.Ceiling(crossings[i] - 0.5f)); x < width && x + 0.5f <= crossings[i + 1]; x++)
                        Set(x, y, colour);
            }
        }

        private static void Cells(float w, float h, Action<float, float> draw)
        {
            for (var y = Step / 2; y < h; y += Step)
            for (var x = Step / 2; x < w; x += Step)
                draw(x, y);
        }

        private void Set(Vector2 at, (byte, byte, byte) colour) => Set((int)Math.Floor(at.X), (int)Math.Floor(at.Y), colour);

        private void Set(int x, int y, (byte R, byte G, byte B) colour)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
                return;
            var i = (y * width + x) * 4;
            (Pixels[i], Pixels[i + 1], Pixels[i + 2], Pixels[i + 3]) = (colour.R, colour.G, colour.B, 255);
        }
    }
}
