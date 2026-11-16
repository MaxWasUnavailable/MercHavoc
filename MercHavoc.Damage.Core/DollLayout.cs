using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Damage.Core;

/// <summary>A part of a <see cref="DollLayout" />: a box or bar in the doll's units, from its top left.</summary>
/// <param name="Section">The section shown, or null for the hull.</param>
/// <param name="X">Left edge.</param>
/// <param name="Y">Top edge.</param>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
/// <param name="Vertical">True for a box that fills from the bottom, false for a bar that fills from the left.</param>
public sealed record DollPart(string? Section, double X, double Y, double Width, double Height, bool Vertical);

/// <summary>
///     The schematic paper doll of a vehicle's sections: the hull between the left and right arms (the hull takes the
///     full width without arms), other sections as bars below, in units to scale to the space drawn in.
/// </summary>
public sealed class DollLayout
{
    private const string LeftArm = "arm-left";
    private const string RightArm = "arm-right";
    private const double ArmWidth = 52, HullWidth = 64, BoxHeight = 86, BarHeight = 20, Gap = 4;

    private DollLayout(double width, double height, IReadOnlyList<DollPart> parts)
    {
        Width = width;
        Height = height;
        Parts = parts;
    }

    /// <summary>The doll's width in units.</summary>
    public double Width { get; }

    /// <summary>The doll's height in units.</summary>
    public double Height { get; }

    /// <summary>
    ///     The parts: left arm, hull and right arm (just the hull without arms; both arm boxes when the vehicle has
    ///     either), then a bar per other section in the given order.
    /// </summary>
    public IReadOnlyList<DollPart> Parts { get; }

    /// <summary>The doll of a vehicle with <paramref name="sections" />.</summary>
    public static DollLayout Of(IEnumerable<string> sections)
    {
        var names = sections.Distinct().ToList();
        var width = ArmWidth * 2 + HullWidth + Gap * 2;
        var parts = new List<DollPart>();
        if (names.Contains(LeftArm) || names.Contains(RightArm))
        {
            parts.Add(new DollPart(LeftArm, 0, 0, ArmWidth, BoxHeight, true));
            parts.Add(new DollPart(null, ArmWidth + Gap, 0, HullWidth, BoxHeight, true));
            parts.Add(new DollPart(RightArm, ArmWidth + HullWidth + Gap * 2, 0, ArmWidth, BoxHeight, true));
        }
        else
            parts.Add(new DollPart(null, 0, 0, width, BoxHeight, true));

        var y = BoxHeight;
        foreach (var other in names.Where(n => n != LeftArm && n != RightArm))
        {
            parts.Add(new DollPart(other, 0, y + Gap, width, BarHeight, false));
            y += Gap + BarHeight;
        }

        return new DollLayout(width, y, parts);
    }
}
