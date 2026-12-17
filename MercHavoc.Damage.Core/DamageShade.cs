using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Damage.Core;

/// <summary>How a chassis picture and a damage readout show the state of a section or the hull, graded by the structure left.</summary>
public enum DamageShade
{
    /// <summary>At least 85% of its structure left.</summary>
    Healthy,

    /// <summary>65% to 84% of its structure left.</summary>
    LightlyDamaged,

    /// <summary>40% to 64% of its structure left.</summary>
    Damaged,

    /// <summary>20% to 39% of its structure left.</summary>
    HeavilyDamaged,

    /// <summary>Some structure left, less than 20%.</summary>
    Critical,

    /// <summary>No structure left.</summary>
    Destroyed
}

/// <summary>
///     The shade of a condition and its colour: green while healthy, through yellow, amber and orange to red near zero,
///     and grey when destroyed. The grade follows the whole percentage the player reads (<see cref="Percentages.Whole" />).
/// </summary>
public static class DamageShades
{
    // The least whole percentage of each shade above critical.
    private static readonly (int From, DamageShade Shade)[] Grades =
    [
        (85, DamageShade.Healthy),
        (65, DamageShade.LightlyDamaged),
        (40, DamageShade.Damaged),
        (20, DamageShade.HeavilyDamaged)
    ];

    /// <summary>The shade of a part with <paramref name="structure" /> left, as a fraction of full.</summary>
    public static DamageShade Of(double structure)
    {
        if (structure <= 0)
            return DamageShade.Destroyed;
        var percent = Percentages.WholeOf(structure);
        foreach (var (from, shade) in Grades)
            if (percent >= from)
                return shade;
        return DamageShade.Critical;
    }

    /// <summary>The colour of <paramref name="shade" />: of a part's line art on a chassis picture and of its condition in text.</summary>
    public static (byte R, byte G, byte B) Color(DamageShade shade) => shade switch
    {
        DamageShade.Healthy => (122, 190, 110),
        DamageShade.LightlyDamaged => (214, 208, 84),
        DamageShade.Damaged => (236, 164, 40),
        DamageShade.HeavilyDamaged => (240, 116, 44),
        DamageShade.Critical => (226, 64, 48),
        _ => (140, 140, 140)
    };
}

/// <summary>The shades a chassis picture is tinted with: the hull's and each damaged section's; other sections are healthy.</summary>
public sealed class PictureShades
{
    private readonly IReadOnlyDictionary<string, DamageShade> _sections;

    /// <summary>Shades with the hull's and the given sections' shades.</summary>
    public PictureShades(DamageShade hull, IReadOnlyDictionary<string, DamageShade> sections)
    {
        Hull = hull;
        _sections = sections;
        Key = string.Join(";", new[] { $"hull={(int)hull}" }.Concat(sections.OrderBy(s => s.Key, System.StringComparer.Ordinal).Select(s => $"{s.Key}={(int)s.Value}")));
    }

    /// <summary>The hull's shade.</summary>
    public DamageShade Hull { get; }

    /// <summary>A text equal for equal shades, to cache a tinted picture by.</summary>
    public string Key { get; }

    /// <summary>The shades of a unit with <paramref name="hull" /> condition and the given section structures, as fractions of full.</summary>
    public static PictureShades From(double hull, IEnumerable<(string Section, double Structure)> sections) =>
        new(DamageShades.Of(hull), sections.ToDictionary(s => s.Section, s => DamageShades.Of(s.Structure)));

    /// <summary>The shade of <paramref name="section" />, or of the hull for null.</summary>
    public DamageShade Of(string? section) =>
        section == null ? Hull : _sections.TryGetValue(section, out var shade) ? shade : DamageShade.Healthy;
}
