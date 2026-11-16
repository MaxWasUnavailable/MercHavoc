using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Damage.Core;

/// <summary>How a chassis picture shows the state of a section or the hull.</summary>
public enum DamageShade
{
    /// <summary>At least half its structure left.</summary>
    Healthy,

    /// <summary>Less than half its structure left.</summary>
    Damaged,

    /// <summary>No structure left.</summary>
    Destroyed
}

/// <summary>The shade of a condition.</summary>
public static class DamageShades
{
    /// <summary>Below this share of its structure a part is damaged, as the HUD doll turns it amber.</summary>
    public const double DamagedBelow = 0.5;

    /// <summary>The shade of a part with <paramref name="structure" /> left, as a fraction of full.</summary>
    public static DamageShade Of(double structure) =>
        structure <= 0 ? DamageShade.Destroyed : structure < DamagedBelow ? DamageShade.Damaged : DamageShade.Healthy;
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
        Key = string.Join(";", new[] { $"hull={hull}" }.Concat(sections.OrderBy(s => s.Key, System.StringComparer.Ordinal).Select(s => $"{s.Key}={s.Value}")));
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
