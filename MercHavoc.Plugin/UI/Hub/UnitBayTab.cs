using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.Units;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>
///     The hub's unit bay: the outfit's units with their chassis, condition, state, squad membership, loadout and
///     repair, the selected one marked, and the stock and chassis pieces with counts. Any unit can be selected, also
///     one sharing its chassis with the selected unit, a damaged unit can be repaired, and the vehicle builder opens
///     on the selected unit. Units join and leave the squad (<see cref="OutfitSquad" />) here.
/// </summary>
[Feature(UnitBay.FeatureName)]
internal sealed class UnitBayTab : IHubTab
{
    /// <summary>The tab's title.</summary>
    public const string TabTitle = "Unit bay";

    private const float ActionWidth = 300;

    private Func<string, string>? _names;

    public string Title => TabTitle;

    public int Order => 20;

    public void Draw(HubContext context)
    {
        _names ??= GameContent.Names();
        var squad = SquadDeployment.IsAvailable ? OutfitSquad.Squad : null;
        DrawSelected(context);
        DrawSquad(context, squad);
        GUILayout.Space(12);
        DrawUnits(context, squad);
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
                var hub = HubMenu.Instance;
                if (hub != null)
                    hub.Close();
                UnitBay.OpenBuilder();
            });
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        if (selected != null)
            GUILayout.Label("It deploys on the next contract, and the vehicle builder fits it.", style.Note);
    }

    // A destroyed weapon section or low condition, which the unit takes into its next mission unless it is repaired.
    private static void DrawWarning(HubContext context, UnitInstance unit)
    {
        var problems = new List<string>();
        var destroyed = unit.DestroyedSections.ToList();
        if (destroyed.Count > 0)
            problems.Add($"{string.Join(", ", destroyed)} destroyed, {(destroyed.Count == 1 ? "its" : "their")} weapons offline");
        if (unit.HasLowCondition)
            problems.Add($"{unit.ConditionPercent}% condition");
        if (problems.Count > 0)
            GUILayout.Label($"Warning: {string.Join("; ", problems)}. Repair it before it deploys.", context.Style.Error);
    }

    private static void DrawSquad(HubContext context, Squad? squad)
    {
        if (squad == null)
            return;
        var company = context.Company;
        var lancemates = squad.Lancemates.Select(id => company.Units.FirstOrDefault(u => u.Id == id)?.ToString() ?? $"#{id}").ToList();
        GUILayout.Label($"Squad ({lancemates.Count}/{Squad.MaxLancemates}): {(lancemates.Count == 0 ? "no lancemates" : string.Join(", ", lancemates))}",
            context.Style.Label);
        GUILayout.Label("Lancemates deploy beside the selected unit, unless they are in work.", context.Style.Note);
    }

    private void DrawUnits(HubContext context, Squad? squad)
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
            GUILayout.Label(string.Join("  |  ", Facts(company, unit, squad)), style.Note);
            GUILayout.Label(Loadout(unit.Loadout), style.Note);
            DrawWarning(context, unit);
            if (UnitRepairs.Quote(unit) is { IsEmpty: false } quote)
                GUILayout.Label($"Repair: {UnitRepairs.Describe(quote)}", style.Note);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical(GUILayout.Width(ActionWidth));
            if (selected)
                GUILayout.Label("Selected", style.Note, GUILayout.Width(ActionWidth));
            else if (MenuButton.Draw($"Select {unit}", style.Button, GUILayout.Width(ActionWidth)))
                context.Run(() => UnitBay.Select(unit.Id));
            if (squad != null)
                DrawSquadButton(context, squad, unit, selected);
            if (company.Timeline.JobOf(unit.Id) == null && UnitRepairs.Quote(unit) is { IsEmpty: false } &&
                MenuButton.Draw($"Repair {unit}", style.Button, GUILayout.Width(ActionWidth)))
                context.Run(() => UnitRepairs.Repair(unit.Id));
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }
    }

    private static void DrawSquadButton(HubContext context, Squad squad, UnitInstance unit, bool selected)
    {
        if (squad.Lancemates.Contains(unit.Id))
        {
            if (MenuButton.Draw($"Remove #{unit.Id} from squad", context.Style.Button, GUILayout.Width(ActionWidth)))
                context.Run(() => OutfitSquad.Remove(unit.Id));
        }
        else if (!selected)
        {
            GUI.enabled = squad.Lancemates.Count < Squad.MaxLancemates && Squad.Refusal(context.Company, unit.Id) == LancemateRefusal.None;
            if (MenuButton.Draw($"Add #{unit.Id} to squad", context.Style.Button, GUILayout.Width(ActionWidth)))
                context.Run(() => OutfitSquad.Add(unit.Id));
            GUI.enabled = true;
        }
    }

    // What the bay knows about a unit, one entry each, shown on one line.
    private IEnumerable<string> Facts(Company company, UnitInstance unit, Squad? squad)
    {
        yield return _names!(unit.Chassis);
        yield return $"{unit.ConditionPercent}% condition";
        yield return company.Timeline.JobOf(unit.Id) is { } job ? $"in work until {HubText.Date(job.Completes)}"
            : unit.Wrecked ? "wreck: repair it to deploy"
            : "ready";
        if (unit.Sections.Count > 0)
            yield return UnitSections.Describe(unit, _names!);
        if (squad != null && squad.Lancemates.Contains(unit.Id))
            yield return Squad.Refusal(company, unit.Id) is var refusal and not LancemateRefusal.None
                ? $"in squad, stays behind: {OutfitSquad.Describe(refusal)}"
                : "in squad";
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

        var pieces = context.Company.ChassisPieces.Items;
        if (pieces.Count == 0)
            return;
        GUILayout.Space(12);
        GUILayout.Label("Chassis pieces", style.Heading);
        var needed = OutfitDebrief.Rules?.Salvage;
        foreach (var piece in pieces.OrderBy(piece => _names!(piece.Item), StringComparer.OrdinalIgnoreCase))
            GUILayout.Label($"{_names!(piece.Item)}: {piece.Count}{(needed == null ? "" : $" of {needed.PiecesFor(piece.Item)}")} pieces", style.Label);
    }
}
