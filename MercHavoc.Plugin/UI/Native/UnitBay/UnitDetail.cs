using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Text;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.Units;
using UnityEngine;
using Bay = MercHavoc.Plugin.Units.UnitBay;

namespace MercHavoc.Plugin.UI.Native.UnitBay;

/// <summary>
///     The unit bay's detail column for a unit: "Select" and "Open vehicle builder" (with why nothing can be fitted on a
///     unit in work), a warning for a destroyed weapon section or low condition, the chassis picture tinted by section
///     damage with each section's condition (<see cref="SectionPicture" />), the unit's chassis, variant, condition, state and squad
///     membership, its traits, its loadout, its repair quote per part with "Repair", the squad with "Add to squad" or
///     "Remove from squad", and the chassis' stats.
/// </summary>
internal static class UnitDetail
{
    private const float ButtonSpacing = 8f;

    public static void Build(PageContext context, Transform parent, UnitInstance unit, GameItems items)
    {
        var company = context.Company;
        var selected = unit == company.SelectedUnit;
        var state = company.StateOf(unit);
        var squad = SquadDeployment.IsAvailable ? OutfitSquad.Squad : null;

        NativeWidgets.Header(parent, unit.ToString());
        var actions = NativeWidgets.Row(parent, ButtonSpacing);
        NativeWidgets.Button(actions, "Select", () => context.Run(() => Bay.Select(unit.Id)), !selected);
        NativeWidgets.Button(actions, "Open vehicle builder", () => context.Run(() => OpenBuilder(company, unit)));
        NativeWidgets.Label(parent, selected
            ? "Selected: it deploys on the next contract, and the vehicle builder fits it."
            : "Select makes it the unit that deploys on the next contract; opening the vehicle builder on it selects it too.", NativeWidgets.MutedColor);
        if (state.Readiness == UnitReadiness.InWork)
            NativeWidgets.Label(parent, $"{MercText.State(state)}: the vehicle builder shows its loadout, but nothing can be fitted on it until then.",
                NativeWidgets.MutedColor);
        if (Warning(unit) is { } warning)
            NativeWidgets.Label(parent, warning, NativeWidgets.RefusalColor);

        NativeWidgets.SubHeader(parent, "Sections");
        SectionPicture.Large(parent, items, UnitDamage.Of(unit));

        NativeWidgets.SubHeader(parent, "Unit");
        NativeWidgets.PropertyRow(parent, "Chassis", items.Name(unit.Chassis));
        if (unit.Variant != null)
            NativeWidgets.PropertyRow(parent, "Variant", UnitVariants.Current.Find(unit.Variant)?.Name ?? unit.Variant);
        if (unit.Changes.Locked.Items.Any())
            NativeWidgets.PropertyRow(parent, "Locked", string.Join(", ", unit.Changes.Locked.Items.Select(items.Name)));
        Row(parent, "Condition", $"{unit.ConditionPercent}%", unit.HasLowCondition);
        Row(parent, "State", MercText.State(state), state.Readiness == UnitReadiness.Wreck);
        if (squad != null)
            NativeWidgets.PropertyRow(parent, "Squad", Membership(company, squad, unit));

        Traits(parent, unit.Changes.Traits);
        Loadout(parent, unit.Loadout, items);

        if (UnitRepairs.Quote(unit) is { IsEmpty: false } quote)
        {
            NativeWidgets.SubHeader(parent, "Repair");
            foreach (var line in quote.Lines)
                NativeWidgets.PropertyRow(parent, Formats.Capitalised(SectionNames.Display(line.Part)), $"{MercText.Scrip(line.Cost)}, {MercText.Days(line.Days)}");
            NativeWidgets.PropertyRow(parent, "Total", $"{MercText.Scrip(quote.Cost)}, {MercText.Days(quote.Days)}");
            if (state.Readiness != UnitReadiness.InWork)
                NativeWidgets.Button(parent, "Repair", () => context.Run(() => UnitRepairs.Repair(unit.Id)));
        }

        if (squad != null)
            BuildSquad(context, parent, squad, unit, selected);

        var chassis = items.Find(unit.Chassis);
        if (chassis != null)
        {
            NativeWidgets.SubHeader(parent, items.Name(unit.Chassis));
            NativeWidgets.ItemProperties(parent, chassis);
        }
    }

    // The selected unit is swapped in for the builder, which fits the selected unit.
    private static void OpenBuilder(Company company, UnitInstance unit)
    {
        if (company.SelectedUnit != unit)
            Bay.Select(unit.Id);
        Bay.OpenBuilder();
    }

    private static void BuildSquad(PageContext context, Transform parent, Squad squad, UnitInstance unit, bool selected)
    {
        var company = context.Company;
        NativeWidgets.SubHeader(parent, $"Squad ({squad.Squadmates.Count}/{Squad.MaxSquadmates})");
        if (squad.Squadmates.Count == 0)
            NativeWidgets.Label(parent, "No squadmates.");
        foreach (var id in squad.Squadmates)
            NativeWidgets.PropertyRow(parent, company.Units.FirstOrDefault(u => u.Id == id)?.ToString() ?? $"#{id}",
                Squad.Refusal(company, id) is var refusal and not SquadmateRefusal.None ? $"Stays behind: {OutfitSquad.Describe(refusal)}" : "Deploys");
        NativeWidgets.Label(parent, "Squadmates deploy beside the selected unit, unless they are in work.", NativeWidgets.MutedColor);

        if (squad.Squadmates.Contains(unit.Id))
            NativeWidgets.Button(parent, "Remove from squad", () => context.Run(() => OutfitSquad.Remove(unit.Id)));
        else if (!selected)
            NativeWidgets.Button(parent, "Add to squad", () => context.Run(() => OutfitSquad.Add(unit.Id)),
                squad.Squadmates.Count < Squad.MaxSquadmates && Squad.Refusal(company, unit.Id) == SquadmateRefusal.None);
    }

    private static string Membership(Company company, Squad squad, UnitInstance unit)
    {
        if (unit == company.SelectedUnit)
            return "Selected unit";
        if (!squad.Squadmates.Contains(unit.Id))
            return "Not in squad";
        return Squad.Refusal(company, unit.Id) is var refusal and not SquadmateRefusal.None
            ? $"Squadmate, stays behind: {OutfitSquad.Describe(refusal)}"
            : "Squadmate";
    }

    /// <summary>A "Traits" sub-header with each of <paramref name="traits" />: its name, its effects and its description; nothing without traits.</summary>
    public static void Traits(Transform parent, IReadOnlyList<Trait> traits)
    {
        if (traits.Count == 0)
            return;
        NativeWidgets.SubHeader(parent, "Traits");
        foreach (var trait in traits)
        {
            NativeWidgets.PropertyRow(parent, trait.Name, Formats.Capitalised(trait.Summary));
            NativeWidgets.Label(parent, trait.Description, NativeWidgets.MutedColor);
        }
    }

    /// <summary>A "Loadout" sub-header with the weapons, modules and support items of <paramref name="loadout" />, counted by name.</summary>
    public static void Loadout(Transform parent, UnitLoadout loadout, GameItems items)
    {
        NativeWidgets.SubHeader(parent, "Loadout");
        NativeWidgets.PropertyRow(parent, "Weapons", Counted(loadout.Weapons.Select(w => w.Item), items));
        NativeWidgets.PropertyRow(parent, "Modules", Counted(loadout.Modules.Select(m => m.Item), items));
        NativeWidgets.PropertyRow(parent, "Support", Counted(loadout.Supports.Select(s => s.Item), items));
    }

    // A destroyed weapon section or low condition, which the unit takes into its next mission unless it is repaired.
    private static string? Warning(UnitInstance unit)
    {
        var problems = new List<string>();
        var destroyed = unit.DestroyedSections.Select(SectionNames.Display).ToList();
        if (destroyed.Count > 0)
            problems.Add($"{string.Join(", ", destroyed)} destroyed, {(destroyed.Count == 1 ? "its" : "their")} weapons offline");
        if (unit.HasLowCondition)
            problems.Add($"{unit.ConditionPercent}% condition");
        return problems.Count == 0 ? null : $"Warning: {string.Join("; ", problems)}. Repair it before it deploys.";
    }

    // A value shown in the game's negative colour when it is a problem.
    private static void Row(Transform parent, string name, string value, bool problem)
    {
        var row = NativeWidgets.PropertyRow(parent, name, value);
        if (problem)
            row.SetModifierValue("", false);
    }

    private static string Counted(IEnumerable<string> guids, GameItems items)
    {
        var counted = guids
            .GroupBy(guid => guid, StringComparer.OrdinalIgnoreCase)
            .Select(group => $"{group.Count()}x {items.Name(group.Key)}")
            .ToList();
        return counted.Count == 0 ? "None" : string.Join(", ", counted);
    }
}
