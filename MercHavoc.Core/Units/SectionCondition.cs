using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Units;

/// <summary>The condition of one of a unit's weapon sections, as it came back from its last mission.</summary>
/// <param name="Section">The section's name on the unit's chassis (e.g. <c>arm-left</c>).</param>
/// <param name="Structure">Remaining structure as a fraction of full; 0 is destroyed.</param>
/// <param name="Armor">Remaining armor as a fraction of full.</param>
/// <param name="Items">The items the section carried when it was destroyed, which risk loss in the debrief; empty while intact.</param>
/// <param name="Mounts">The weapon mount of each of <paramref name="Items" />, in the same order.</param>
/// <param name="LockedItems">The unit's locked items the destroyed section carried, which its repair restores.</param>
public sealed record SectionCondition(
    string Section,
    double Structure,
    double Armor,
    IReadOnlyList<string> Items,
    IReadOnlyList<int> Mounts,
    IReadOnlyList<string> LockedItems)
{
    /// <summary>True once the section's structure is gone.</summary>
    public bool Destroyed => Structure <= 0;

    /// <summary>Each of <see cref="Items" /> with its mount.</summary>
    public IEnumerable<(string Item, int? Mount)> MountedItems => Items.Select((item, i) => (item, (int?)Mounts[i]));

    /// <summary>
    ///     This condition with its items rolled: the damage stays, the items are no longer at risk, and
    ///     <paramref name="locked" />, the unit's locked items among them, wait for the section's repair.
    /// </summary>
    public SectionCondition Rolled(IReadOnlyList<string> locked) => this with { Items = [], Mounts = [], LockedItems = LockedItems.Concat(locked).ToList() };
}
