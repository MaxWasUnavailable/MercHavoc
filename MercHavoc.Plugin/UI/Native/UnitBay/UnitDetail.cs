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
///     (<see cref="SectionPicture" />), the unit's rows (<see cref="StatCards.Unit" />) and its repair quote per part with
///     the berths and "Repair", disabled while the funds don't cover it or every berth is busy.
/// </summary>
internal static class UnitDetail
{
    public static void Build(PageContext context, Transform parent, UnitInstance unit, GameItems items)
    {
        var company = context.Company;

        NativeFields.HeaderField(parent, NativeWidgets.UnitLabel(unit), unit.Nickname ?? "", unit.DefaultName, UnitNickname.MaxLength,
            name => context.Run(() => ActiveOutfit.Rename(unit.Id, name)));
        NativeWidgets.Button(parent, "Open Vehicle Builder", () => context.Run(() => Bay.OpenBuilder(unit.Id)));
        if (Warning(unit) is { } warning)
            NativeWidgets.Label(parent, warning, NativeWidgets.RefusalColor);

        NativeWidgets.SubHeader(parent, "Sections");
        SectionPicture.Large(parent, items, UnitDamage.Of(unit));

        var table = StatTable.Create(parent);
        NativeWidgets.SubHeader(table, "Unit");
        StatCards.Unit(table, company, unit, items);
        if (UnitRepairs.Quote(unit) is { IsEmpty: false } quote)
        {
            var inWork = company.StateOf(unit).Readiness == UnitReadiness.InWork;
            StatTable.Part(table, "Repair", [.. RepairRows.Of(quote), RepairRows.Total(quote, company.Funds), .. inWork ? [] : new[] { RepairRows.Berths(company) }]);
            if (!inWork)
                NativeWidgets.Button(parent, "Repair", () => context.Run(() => UnitRepairs.Repair(unit.Id)), company.RepairRefusalOf(unit, quote) == RepairRefusal.None);
        }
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
}
