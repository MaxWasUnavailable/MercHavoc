using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Text;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Hud;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;
using Bay = MercHavoc.Plugin.Units.UnitBay;

namespace MercHavoc.Plugin.UI.Native.UnitBay;

/// <summary>
///     The unit bay's detail column for a unit: its label as a header that renames it in place
///     (<see cref="NativeFields.HeaderField" />, <see cref="UnitNickname" />), "Open Vehicle Builder" on it, a warning for a destroyed weapon section or
///     low condition, the chassis picture tinted by section damage with each section's condition
///     (<see cref="SectionPicture" />), the unit's chassis, variant, condition and state, its traits, its loadout, its
///     repair quote per part with "Repair", and the chassis' stats.
/// </summary>
internal static class UnitDetail
{
    public static void Build(PageContext context, Transform parent, UnitInstance unit, GameItems items)
    {
        var company = context.Company;
        var state = company.StateOf(unit);

        NativeFields.HeaderField(parent, NativeWidgets.UnitLabel(unit), unit.Nickname ?? "", unit.DefaultName, UnitNickname.MaxLength,
            name => context.Run(() => ActiveOutfit.Rename(unit.Id, name)));
        NativeWidgets.Button(parent, "Open Vehicle Builder", () => context.Run(() => Bay.OpenBuilder(unit.Id)));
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
        ConditionRow(parent, unit);
        Row(parent, "State", MercText.State(state), state.Readiness == UnitReadiness.Wreck);

        Traits(parent, unit.Changes.Traits);
        Loadout(parent, unit.Loadout, unit.Chassis, unit.Changes, items);

        if (UnitRepairs.Quote(unit) is { IsEmpty: false } quote)
        {
            NativeWidgets.SubHeader(parent, "Repair");
            foreach (var line in quote.Lines)
                NativeWidgets.PropertyRow(parent, Formats.Capitalised(SectionNames.Display(line.Part)), $"{MercText.Scrip(line.Cost)}, {MercText.Days(line.Days)}");
            NativeWidgets.PropertyRow(parent, "Total", $"{MercText.Scrip(quote.Cost)}, {MercText.Days(quote.Days)}");
            if (state.Readiness != UnitReadiness.InWork)
                NativeWidgets.Button(parent, "Repair", () => context.Run(() => UnitRepairs.Repair(unit.Id)));
        }

        var chassis = items.Find(unit.Chassis);
        if (chassis != null)
        {
            NativeWidgets.SubHeader(parent, items.Name(unit.Chassis));
            NativeWidgets.ItemProperties(parent, chassis);
        }
    }

    /// <summary>
    ///     A "Traits" sub-header with each of <paramref name="traits" />: its name, its effects and, with
    ///     <paramref name="descriptions" />, its description; nothing without traits.
    /// </summary>
    public static void Traits(Transform parent, IReadOnlyList<Trait> traits, bool descriptions = true)
    {
        if (traits.Count == 0)
            return;
        NativeWidgets.SubHeader(parent, "Traits");
        foreach (var trait in traits)
        {
            NativeWidgets.PropertyRow(parent, trait.Name, Formats.Capitalised(trait.Summary));
            if (descriptions)
                NativeWidgets.Label(parent, trait.Description, NativeWidgets.MutedColor);
        }
    }

    /// <summary>
    ///     A "Loadout" sub-header with the weapons and modules of <paramref name="loadout" />, counted by name, after the
    ///     weapon mounts left of the <paramref name="chassis" />'s when <paramref name="changes" /> removes any.
    /// </summary>
    public static void Loadout(Transform parent, UnitLoadout loadout, string chassis, ChassisChanges changes, GameItems items)
    {
        NativeWidgets.SubHeader(parent, "Loadout");
        var removed = changes.WeaponMounts.Count(mount => mount.Spec.IsRemoved);
        if (removed > 0 && items.Find(chassis) is VehicleItemData vehicle && vehicle.WeaponMounts is { } mounts)
            NativeWidgets.PropertyRow(parent, "Weapon mounts", $"{mounts.Count - removed} of {mounts.Count}");
        NativeWidgets.PropertyRow(parent, "Weapons", Counted(loadout.Weapons.Select(w => w.Item), items));
        NativeWidgets.PropertyRow(parent, "Modules", Counted(loadout.Modules.Select(m => m.Item), items));
    }

    /// <summary>"Left arm destroyed; low condition": a destroyed weapon section or low condition, which the unit takes into its next mission unless it is repaired; null without.</summary>
    public static string? Warning(UnitInstance unit)
    {
        var problems = new List<string>();
        var destroyed = unit.DestroyedSections.Select(SectionNames.Display).ToList();
        if (destroyed.Count > 0)
            problems.Add($"{string.Join(", ", destroyed)} destroyed");
        if (unit.HasLowCondition)
            problems.Add("low condition");
        return problems.Count == 0 ? null : Formats.Capitalised(string.Join("; ", problems));
    }

    /// <summary>The unit's condition as a property row, in the colour of its shade (<see cref="DamageShades" />).</summary>
    public static void ConditionRow(Transform parent, UnitInstance unit) =>
        NativeWidgets.PropertyRow(parent, "Condition", $"{unit.ConditionPercent}%", SectionHud.ColorOf(DamageShades.Of(unit.Condition)));

    /// <summary>A property row whose value is shown in the game's negative colour when it is a <paramref name="problem" />.</summary>
    public static void Row(Transform parent, string name, string value, bool problem)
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
