using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>
///     The hub's unit bay: the outfit's units with their chassis, condition, state and loadout, the selected one marked,
///     and the stock with counts. Any unit can be selected, also one sharing its chassis with the selected unit, and the
///     vehicle builder opens on the selected unit.
/// </summary>
[Feature(UnitBay.FeatureName)]
internal sealed class UnitBayTab : IHubTab
{
    private const float ActionWidth = 300;

    private Func<string, string>? _names;

    public string Title => "Unit bay";

    public int Order => 20;

    public void Draw(HubContext context)
    {
        _names ??= GameContent.Names();
        DrawSelected(context);
        GUILayout.Space(12);
        DrawUnits(context);
        GUILayout.Space(12);
        DrawStock(context);
    }

    private static void DrawSelected(HubContext context)
    {
        var style = context.Style;
        var selected = context.Company.SelectedUnit;
        GUILayout.BeginHorizontal();
        GUILayout.Label(selected == null ? "The outfit has no units." : $"Selected: {selected}", style.Heading);
        GUILayout.FlexibleSpace();
        GUI.enabled = selected != null;
        if (MenuButton.Draw("Open vehicle builder", style.Button, GUILayout.Width(ActionWidth)))
            context.Run(() =>
            {
                UnitBay.OpenBuilder();
                var hub = HubMenu.Instance;
                if (hub != null)
                    hub.Close();
            });
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        if (selected != null)
            GUILayout.Label("It deploys on the next contract, and the vehicle builder fits it.", style.Note);
    }

    private void DrawUnits(HubContext context)
    {
        var style = context.Style;
        var company = context.Company;
        GUILayout.Label("Units", style.Heading);
        foreach (var unit in company.Units)
        {
            var selected = unit == company.SelectedUnit;
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(selected ? $"{unit} (selected)" : unit.ToString(), selected ? style.Heading : style.Label);
            GUILayout.Label(string.Join("  |  ", Facts(company, unit)), style.Note);
            GUILayout.Label(Loadout(unit.Loadout), style.Note);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (selected)
                GUILayout.Label("Selected", style.Note, GUILayout.Width(ActionWidth));
            else if (MenuButton.Draw($"Select {unit}", style.Button, GUILayout.Width(ActionWidth)))
                context.Run(() => UnitBay.Select(unit.Id));
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }
    }

    // What the bay knows about a unit, one entry each, shown on one line.
    private IEnumerable<string> Facts(Company company, UnitInstance unit)
    {
        yield return _names!(unit.Chassis);
        yield return $"{unit.Condition.ToString("0%", CultureInfo.InvariantCulture)} condition";
        yield return company.Timeline.JobOf(unit.Id) is { } job ? $"in work until {HubText.Date(job.Completes)}" : "ready";
        if (unit.Sections.Count > 0)
            yield return UnitSections.Describe(unit, _names!);
    }

    private string Loadout(UnitLoadout loadout) =>
        $"Weapons: {Items(loadout.Weapons.Select(w => w.Item))}  |  Modules: {Items(loadout.Modules.Select(m => m.Item))}  |  " +
        $"Support: {Items(loadout.Supports.Select(s => s.Item))}";

    private string Items(IEnumerable<string> items)
    {
        var counted = items
            .GroupBy(item => item, StringComparer.OrdinalIgnoreCase)
            .Select(group => $"{group.Count()}x {_names!(group.Key)}")
            .ToList();
        return counted.Count == 0 ? "none" : string.Join(", ", counted);
    }

    private void DrawStock(HubContext context)
    {
        var style = context.Style;
        GUILayout.Label("Stock", style.Heading);
        var items = context.Company.Stock.Items;
        if (items.Count == 0)
            GUILayout.Label("Nothing in stock.", style.Note);
        foreach (var item in items.OrderBy(item => _names!(item.Item), StringComparer.OrdinalIgnoreCase))
            GUILayout.Label($"{item.Count}x {_names!(item.Item)}", style.Label);
    }
}
