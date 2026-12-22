using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Bases;

/// <summary>
///     The drawing of the base (<see cref="BaseDrawingFile" />): layers over one another, each showing one picture, all of
///     them on a canvas of one size.
/// </summary>
/// <param name="Width">The canvas's width in pixels.</param>
/// <param name="Height">The canvas's height in pixels.</param>
/// <param name="Layers">The layers from back to front: a section by its id, or a part without upgrades.</param>
public sealed record BaseDrawing(int Width, int Height, IReadOnlyList<string> Layers)
{
    /// <summary>The layer of the plates over a worn base, one with a damaged section.</summary>
    public const string Patches = "patches";

    private const string Empty = "empty";
    private const string Damaged = "damaged";

    /// <summary>
    ///     What each layer shows of <paramref name="outfitBase" />, from back to front. A section shows the picture of its
    ///     fitted entry, "empty" without one, or "damaged" while it is damaged; the patches show while any section is. In
    ///     place of a picture that doesn't <paramref name="exist" /> comes the fitted entry's, then "empty".
    /// </summary>
    public IReadOnlyList<LayerPicture> Pictures(OutfitBase outfitBase, Func<string, bool> exist)
    {
        var worn = outfitBase.Sections.Any(section => outfitBase.IsDamaged(section.Id));
        return Layers.Where(layer => worn || layer != Patches).Select(Picture).ToList();

        LayerPicture Picture(string layer)
        {
            var section = BaseCatalog.SectionIds.Contains(layer);
            var wanted = section ? States(layer).Select(state => $"{layer}-{state}").ToList() : [layer];
            var shown = wanted.FirstOrDefault(exist);
            var optional = section ? $"{layer}-{Empty}" : Patches;
            return new LayerPicture(layer, shown, shown == wanted[0] || wanted[0] == optional ? null : wanted[0]);
        }

        IEnumerable<string> States(string section)
        {
            if (outfitBase.IsDamaged(section))
                yield return Damaged;
            if (outfitBase.EntryIn(section) is { } entry)
            {
                yield return entry.Picture;
                yield return entry.Id;
            }

            yield return Empty;
        }
    }

    /// <summary>
    ///     The whole number of screen pixels for a pixel of the drawing with which it fits <paramref name="width" /> by
    ///     <paramref name="height" /> units of <paramref name="scale" /> screen pixels each; at least 1.
    /// </summary>
    public int PixelSize(float width, float height, float scale) =>
        Math.Max(1, (int)Math.Floor(Math.Min(width * scale / Width, height * scale / Height)));

    /// <summary>
    ///     What is seen of <paramref name="layers" />, given from back to front: each without the pixels the masks in front of
    ///     it cover, cut to the area that is left, or null if nothing is.
    /// </summary>
    public IReadOnlyList<VisibleLayer?> Compose(IReadOnlyList<LayerPixels> layers)
    {
        var covered = new bool[Width * Height];
        var visible = new VisibleLayer?[layers.Count];
        for (var i = layers.Count - 1; i >= 0; i--)
        {
            visible[i] = Cut(layers[i], covered);
            var mask = layers[i].Mask;
            for (var pixel = 0; pixel < covered.Length; pixel++)
                covered[pixel] |= mask[pixel] != 0;
        }

        return visible;
    }

    private VisibleLayer? Cut(LayerPixels layer, bool[] covered)
    {
        int left = Width, right = -1, bottom = Height, top = -1;
        for (var y = 0; y < Height; y++)
        for (var x = 0; x < Width; x++)
        {
            var pixel = y * Width + x;
            if (covered[pixel] || (layer.Mask[pixel] | layer.Lines[pixel]) == 0)
                continue;
            left = Math.Min(left, x);
            right = Math.Max(right, x);
            bottom = Math.Min(bottom, y);
            top = Math.Max(top, y);
        }

        if (right < 0)
            return null;

        var (width, height) = (right - left + 1, top - bottom + 1);
        var (lines, mask) = (new byte[width * height], new byte[width * height]);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var from = (bottom + y) * Width + left + x;
            if (covered[from])
                continue;
            lines[y * width + x] = layer.Lines[from];
            mask[y * width + x] = layer.Mask[from];
        }

        return new VisibleLayer(left, bottom, width, height, lines, mask);
    }
}

/// <summary>What a layer of the drawing shows.</summary>
/// <param name="Layer">The layer, a section's by its id.</param>
/// <param name="Picture">The name of its picture, or null if it has none to show.</param>
/// <param name="Missing">The name of the picture it lacks and shows <paramref name="Picture" /> in place of, or null.</param>
public sealed record LayerPicture(string Layer, string? Picture, string? Missing);

/// <summary>A picture of the drawing on the whole canvas: the opacity of each pixel, in rows from the bottom left.</summary>
/// <param name="Lines">The drawn lines.</param>
/// <param name="Mask">The area the picture covers.</param>
public sealed record LayerPixels(byte[] Lines, byte[] Mask);

/// <summary>The part of a layer that is seen: an area of the canvas, from its bottom left, and the pixels in it as in <see cref="LayerPixels" />.</summary>
public sealed record VisibleLayer(int X, int Y, int Width, int Height, byte[] Lines, byte[] Mask);
