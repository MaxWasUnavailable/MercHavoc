using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Damage.Core;

/// <summary>A section sized for one vehicle, with the condition it starts the mission in.</summary>
/// <param name="Definition">What the section is.</param>
/// <param name="MaxStructure">The section's full structure.</param>
/// <param name="MaxArmor">The section's full armor.</param>
/// <param name="Structure">The structure it starts with; 0 means it starts destroyed.</param>
/// <param name="Armor">The armor it starts with.</param>
/// <param name="Items">For a section that starts destroyed, the items it carried when it was destroyed.</param>
/// <param name="Mounts">The weapon mount of each of <paramref name="Items" />, in the same order; empty when not known.</param>
public sealed record PlannedSection(
    SectionDefinition Definition,
    double MaxStructure,
    double MaxArmor,
    double Structure,
    double Armor,
    IReadOnlyList<string> Items,
    IReadOnlyList<int> Mounts)
{
    /// <summary>True if the section starts destroyed.</summary>
    public bool Destroyed => Structure <= 0;
}

/// <summary>
///     The sections to attach to a vehicle: each definition sized as its share of the vehicle's maximum health and armor,
///     with the stored state of the section of the same name applied. Sections without a stored state start intact.
/// </summary>
public sealed class SectionPlan
{
    private SectionPlan(IReadOnlyList<PlannedSection> sections, IReadOnlyList<SectionState> unmatched)
    {
        Sections = sections;
        Unmatched = unmatched;
    }

    /// <summary>The sections, in definition order.</summary>
    public IReadOnlyList<PlannedSection> Sections { get; }

    /// <summary>Stored states whose section isn't among the definitions; they are not applied.</summary>
    public IReadOnlyList<SectionState> Unmatched { get; }

    /// <summary>Plans <paramref name="definitions" /> on a vehicle with <paramref name="maxHealth" /> and <paramref name="maxArmor" />.</summary>
    public static SectionPlan Build(IReadOnlyList<SectionDefinition> definitions, double maxHealth, double maxArmor, IEnumerable<SectionState> states)
    {
        var byName = states.GroupBy(s => s.Section).ToDictionary(g => g.Key, g => g.Last());
        var sections = definitions.Select(definition =>
        {
            var maxStructure = maxHealth * definition.StructureShare;
            var maxSectionArmor = maxArmor * definition.ArmorShare;
            if (!byName.TryGetValue(definition.Name, out var state))
                return new PlannedSection(definition, maxStructure, maxSectionArmor, maxStructure, maxSectionArmor, [], []);
            return new PlannedSection(definition, maxStructure, maxSectionArmor, maxStructure * Clamp(state.Structure), maxSectionArmor * Clamp(state.Armor),
                state.Destroyed ? state.Items : [], state.Destroyed ? state.Mounts : []);
        }).ToList();

        var names = new HashSet<string>(definitions.Select(d => d.Name));
        return new SectionPlan(sections, byName.Values.Where(s => !names.Contains(s.Section)).ToList());
    }

    private static double Clamp(double fraction) => Math.Min(1, Math.Max(0, fraction));
}
