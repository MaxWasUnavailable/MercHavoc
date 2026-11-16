using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Damage.Core;

/// <summary>The chassis pictures a mask is drawn for.</summary>
public enum PictureKind
{
    /// <summary>The tile icon (<c>ItemData.Preview32</c>), as the item tiles show it.</summary>
    Tile,

    /// <summary>The vehicle builder's larger chassis drawing (<c>ItemData.PreviewOutline</c>).</summary>
    Drawing
}

/// <summary>
///     A rectangle of a picture in normalized coordinates: 0 to 1 from the picture's left and top edges, as it is viewed.
///     It holds the points from its left and top edges up to, not including, its right and bottom edges.
/// </summary>
public readonly record struct MaskRect(double Left, double Top, double Right, double Bottom)
{
    /// <summary>True if the rectangle is not empty and lies within the picture.</summary>
    public bool IsValid => Left >= 0 && Top >= 0 && Right <= 1 && Bottom <= 1 && Left < Right && Top < Bottom;

    /// <summary>True if the point (<paramref name="u" />, <paramref name="v" />) lies inside.</summary>
    public bool Contains(double u, double v) => u >= Left && u < Right && v >= Top && v < Bottom;

    /// <summary>True if the two rectangles share some area.</summary>
    public bool Overlaps(MaskRect other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;
}

/// <summary>The area of a section on a picture: the union of its rectangles.</summary>
/// <param name="Section">The section's name on the chassis (e.g. <c>arm-left</c>).</param>
/// <param name="Areas">The rectangles it covers.</param>
public sealed record SectionArea(string Section, IReadOnlyList<MaskRect> Areas)
{
    /// <summary>True if the point (<paramref name="u" />, <paramref name="v" />) lies in one of <see cref="Areas" />.</summary>
    public bool Contains(double u, double v) => Areas.Any(area => area.Contains(u, v));
}

/// <summary>
///     Where a chassis's sections lie on one of its pictures, drawn for a picture of <see cref="Width" /> by
///     <see cref="Height" /> pixels. Whatever no section covers is the hull.
/// </summary>
public sealed class PictureMask
{
    /// <summary>A mask for a picture of the given size with the given section areas, which don't overlap.</summary>
    public PictureMask(int width, int height, IReadOnlyList<SectionArea> sections)
    {
        Width = width;
        Height = height;
        Sections = sections;
    }

    /// <summary>The width in pixels of the picture the mask was drawn for.</summary>
    public int Width { get; }

    /// <summary>The height in pixels of the picture the mask was drawn for.</summary>
    public int Height { get; }

    /// <summary>The sections' areas; empty for a chassis without sections.</summary>
    public IReadOnlyList<SectionArea> Sections { get; }

    /// <summary>True if the mask was drawn for a picture of this size; a picture of another size may show other art.</summary>
    public bool Fits(int width, int height) => width == Width && height == Height;

    /// <summary>The section under the pixel <paramref name="x" />, <paramref name="y" /> (from the top left), or null for the hull.</summary>
    public string? SectionAt(int x, int y)
    {
        double u = (x + 0.5) / Width, v = (y + 0.5) / Height;
        return Sections.FirstOrDefault(s => s.Contains(u, v))?.Section;
    }
}
