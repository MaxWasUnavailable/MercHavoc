using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Units;

/// <summary>The condition of one of a unit's weapon sections, as it came back from its last mission.</summary>
/// <param name="Section">The section's name on the unit's chassis (e.g. <c>arm-left</c>).</param>
/// <param name="Structure">Remaining structure as a fraction of full; 0 is destroyed.</param>
/// <param name="Armor">Remaining armor as a fraction of full.</param>
/// <param name="Items">The items the section carried when it was destroyed, which risk loss in the debrief; empty while intact.</param>
/// <param name="Mounts">The weapon mount of each of <paramref name="Items" />, in the same order; empty when not known.</param>
/// <param name="LockedItems">The unit's locked items the destroyed section carried, which its repair restores; null for none.</param>
public sealed record SectionCondition(
    string Section,
    double Structure,
    double Armor,
    IReadOnlyList<string> Items,
    IReadOnlyList<int>? Mounts = null,
    IReadOnlyList<string>? LockedItems = null)
{
    /// <summary>The weapon mount of each of <see cref="Items" />, in the same order; empty when not known.</summary>
    public IReadOnlyList<int> Mounts { get; init; } = Mounts ?? [];

    /// <summary>The unit's locked items the destroyed section carried, which its repair restores.</summary>
    public IReadOnlyList<string> LockedItems { get; init; } = LockedItems ?? [];

    /// <summary>True once the section's structure is gone.</summary>
    public bool Destroyed => Structure <= 0;

    /// <summary>Each of <see cref="Items" /> with its mount, or a null mount when the mounts aren't known.</summary>
    public IEnumerable<(string Item, int? Mount)> MountedItems =>
        Items.Select((item, i) => (item, Mounts.Count == Items.Count ? Mounts[i] : (int?)null));

    /// <summary>
    ///     This condition with its items rolled: the damage stays, the items are no longer at risk, and
    ///     <paramref name="locked" />, the unit's locked items among them, wait for the section's repair.
    /// </summary>
    public SectionCondition Rolled(IReadOnlyList<string>? locked = null) => this with { Items = [], Mounts = [], LockedItems = LockedItems.Concat(locked ?? []).ToList() };
}
