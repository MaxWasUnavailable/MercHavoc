using System.Collections.Generic;

namespace MercHavoc.Core.Units;

/// <summary>The condition of one of a unit's weapon sections, as it came back from its last mission.</summary>
/// <param name="Section">The section's name on the unit's chassis (e.g. <c>arm-left</c>).</param>
/// <param name="Structure">Remaining structure as a fraction of full; 0 is destroyed.</param>
/// <param name="Armor">Remaining armor as a fraction of full.</param>
/// <param name="Items">The items the section carried when it was destroyed, which risk loss in the debrief; empty while intact.</param>
public sealed record SectionCondition(string Section, double Structure, double Armor, IReadOnlyList<string> Items)
{
    /// <summary>True once the section's structure is gone.</summary>
    public bool Destroyed => Structure <= 0;
}
