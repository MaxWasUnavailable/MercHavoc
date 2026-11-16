using System;
using System.Collections.Generic;

namespace MercHavoc.Damage.Core;

/// <summary>A section's condition, independent of the vehicle's size: what is kept between missions.</summary>
/// <param name="Section">The section's name.</param>
/// <param name="Structure">Remaining structure as a fraction of the section's maximum; 0 is destroyed.</param>
/// <param name="Armor">Remaining armor as a fraction of the section's maximum; 1 for a section without armor.</param>
/// <param name="Items">The items on the section's weapon mounts when it was destroyed; empty while it is intact.</param>
/// <param name="Mounts">The weapon mount of each of <paramref name="Items" />, in the same order; empty when not known.</param>
public sealed record SectionState(string Section, double Structure, double Armor, IReadOnlyList<string> Items, IReadOnlyList<int>? Mounts = null)
{
    /// <summary>The weapon mount of each of <see cref="Items" />, in the same order; empty when not known.</summary>
    public IReadOnlyList<int> Mounts { get; init; } = Mounts ?? [];

    /// <summary>True once the section's structure is gone.</summary>
    public bool Destroyed => Structure <= 0;

    /// <summary>
    ///     The state of a section with the given current and maximum values; <paramref name="items" /> and their
    ///     <paramref name="mounts" /> are kept only if it is destroyed.
    /// </summary>
    public static SectionState Of(string section, double structure, double maxStructure, double armor, double maxArmor, IReadOnlyList<string> items,
        IReadOnlyList<int>? mounts = null)
    {
        var structureFraction = Fraction(structure, maxStructure);
        var destroyed = structureFraction <= 0;
        return new SectionState(section, structureFraction, maxArmor > 0 ? Fraction(armor, maxArmor) : 1, destroyed ? items : [], destroyed ? mounts : []);
    }

    private static double Fraction(double current, double max) => max > 0 ? Math.Min(1, Math.Max(0, current / max)) : 0;
}
