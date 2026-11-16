using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Text;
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
///     unit in work), a warning for a destroyed weapon
///     section or low condition, the unit's chassis, condition, state, damaged sections and squad membership, its
///     loadout, its repair quote per part with "Repair", the squad with "Add to squad" or "Remove from squad", and the
///     chassis' stats.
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

        NativeWidgets.SubHeader(parent, "Unit");
        NativeWidgets.PropertyRow(parent, "Chassis", items.Name(unit.Chassis));
        Row(parent, "Condition", $"{unit.ConditionPercent}%", unit.HasLowCondition);
        Row(parent, "State", MercText.State(state), state.Readiness == UnitReadiness.Wreck);
        foreach (var section in unit.Sections)
            Row(parent, Formats.Capitalised(SectionNames.Display(section.Section)), section.Destroyed
                ? $"Destroyed{(section.Items.Count == 0 ? "" : $" ({string.Join(", ", section.Items.Select(items.Name))})")}"
                : section.Structure.ToString("0%", CultureInfo.InvariantCulture), section.Destroyed);
        if (squad != null)
            NativeWidgets.PropertyRow(parent, "Squad", Membership(company, squad, unit));

        NativeWidgets.SubHeader(parent, "Loadout");
        NativeWidgets.PropertyRow(parent, "Weapons", Counted(unit.Loadout.Weapons.Select(w => w.Item), items));
        NativeWidgets.PropertyRow(parent, "Modules", Counted(unit.Loadout.Modules.Select(m => m.Item), items));
        NativeWidgets.PropertyRow(parent, "Support", Counted(unit.Loadout.Supports.Select(s => s.Item), items));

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
        NativeWidgets.SubHeader(parent, $"Squad ({squad.Lancemates.Count}/{Squad.MaxLancemates})");
        if (squad.Lancemates.Count == 0)
            NativeWidgets.Label(parent, "No lancemates.");
        foreach (var id in squad.Lancemates)
            NativeWidgets.PropertyRow(parent, company.Units.FirstOrDefault(u => u.Id == id)?.ToString() ?? $"#{id}",
                Squad.Refusal(company, id) is var refusal and not LancemateRefusal.None ? $"Stays behind: {OutfitSquad.Describe(refusal)}" : "Deploys");
        NativeWidgets.Label(parent, "Lancemates deploy beside the selected unit, unless they are in work.", NativeWidgets.MutedColor);

        if (squad.Lancemates.Contains(unit.Id))
            NativeWidgets.Button(parent, "Remove from squad", () => context.Run(() => OutfitSquad.Remove(unit.Id)));
        else if (!selected)
            NativeWidgets.Button(parent, "Add to squad", () => context.Run(() => OutfitSquad.Add(unit.Id)),
                squad.Lancemates.Count < Squad.MaxLancemates && Squad.Refusal(company, unit.Id) == LancemateRefusal.None);
    }

    private static string Membership(Company company, Squad squad, UnitInstance unit)
    {
        if (unit == company.SelectedUnit)
            return "Selected unit";
        if (!squad.Lancemates.Contains(unit.Id))
            return "Not in squad";
        return Squad.Refusal(company, unit.Id) is var refusal and not LancemateRefusal.None
            ? $"Lancemate, stays behind: {OutfitSquad.Describe(refusal)}"
            : "Lancemate";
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
