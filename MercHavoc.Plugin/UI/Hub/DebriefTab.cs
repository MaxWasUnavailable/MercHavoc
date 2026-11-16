using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>
///     The hub's debrief of the last settled contract: pay and standing, what became of the units that deployed (with
///     their damage and a repair button), the enemies destroyed, the contract's reward and the salvage pool. While the
///     debrief is open, salvage is picked up to the share's limit and claimed, which closes it.
/// </summary>
internal sealed class DebriefTab : IHubTab
{
    /// <summary>The tab's title.</summary>
    public const string TabTitle = "Debrief";

    private const float ActionWidth = 300;

    private readonly HashSet<int> _picks = [];
    private string? _picksFor;
    private Func<string, string>? _names;

    public string Title => TabTitle;

    public int Order => 5;

    public void Draw(HubContext context)
    {
        var style = context.Style;
        if (context.Company.Debrief is not { } debrief)
        {
            GUILayout.Label("No contract settled yet.", style.Note);
            return;
        }

        _names ??= GameContent.Names();
        if (_picksFor != debrief.ContractId)
        {
            _picks.Clear();
            _picksFor = debrief.ContractId;
        }

        DrawSummary(style, debrief);
        GUILayout.Space(12);
        DrawUnits(context, debrief);
        GUILayout.Space(12);
        DrawSalvage(context, debrief);
    }

    private static void DrawSummary(MenuStyle style, Debrief debrief)
    {
        GUILayout.Label($"{debrief.ContractName} for {debrief.EmployerName}: {Describe(debrief.Ending)}", style.Heading);
        GUILayout.Label($"Mission ended {HubText.Date(debrief.Date)}. Pay {HubText.Scrip(debrief.Pay)}" +
                        $"{(debrief.Bonus > 0 ? $" ({HubText.Scrip(debrief.Bonus)} of it for bonus objectives)" : "")}, " +
                        $"standing {debrief.StandingChange:+0;-0;0}.", style.Label);
    }

    private void DrawUnits(HubContext context, Debrief debrief)
    {
        var style = context.Style;
        GUILayout.Label("Units", style.Heading);
        if (debrief.Units.Count == 0)
            GUILayout.Label("No unit report.", style.Note);
        foreach (var fate in debrief.Units)
        {
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label($"{fate.Name} (#{fate.UnitId}): {Describe(fate.Fate)}", fate.Fate == UnitFateKind.Returned ? style.Label : style.Error);
            if (fate.ItemsLost.Count > 0)
                GUILayout.Label($"Lost: {Items(fate.ItemsLost)}", style.Note);
            if (fate.ItemsKept.Count > 0)
                GUILayout.Label($"{(fate.Fate == UnitFateKind.Lost ? "Saved to stock" : "Survived")}: {Items(fate.ItemsKept)}", style.Note);
            var unit = context.Company.Units.FirstOrDefault(u => u.Id == fate.UnitId);
            var quote = unit == null ? null : UnitRepairs.Quote(unit);
            var inWork = unit != null && context.Company.Timeline.JobOf(unit.Id) != null;
            if (unit != null)
                GUILayout.Label(inWork ? $"In work until {HubText.Date(context.Company.Timeline.JobOf(unit.Id)!.Completes)}."
                    : quote is { IsEmpty: false } ? $"Damage: {UnitRepairs.Describe(quote)}" : "No damage.", style.Note);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (unit != null && !inWork && quote is { IsEmpty: false } &&
                MenuButton.Draw($"Repair {unit}", style.Button, GUILayout.Width(ActionWidth)))
                context.Run(() => UnitRepairs.Repair(unit.Id));
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }

        if (debrief.Kills.Count > 0)
            GUILayout.Label($"Enemies destroyed: {string.Join(", ", debrief.Kills.GroupBy(k => k).Select(g => $"{g.Count()}x {g.Key}"))}", style.Label);
    }

    private void DrawSalvage(HubContext context, Debrief debrief)
    {
        var style = context.Style;
        GUILayout.Label("Salvage", style.Heading);
        if (debrief.Rewards.Count > 0)
            GUILayout.Label($"Contract reward: {string.Join(", ", debrief.Rewards.Select(Describe))}", style.Label);
        if (debrief.Assembled.Count > 0)
            GUILayout.Label($"Assembled from chassis pieces: {string.Join(", ", debrief.Assembled)} (stripped wrecks: repair and fit them before deploying)",
                style.Income);

        if (debrief.SalvagePool.Count == 0)
            GUILayout.Label(debrief.Ending == ContractEnding.Completed ? "The destroyed enemies left nothing worth salvaging." : "No salvage from a failed contract.",
                style.Note);
        else if (debrief.Closed)
            GUILayout.Label($"Claimed: {(debrief.Claimed.Count == 0 ? "nothing" : string.Join(", ", debrief.Claimed.Select(i => Describe(debrief.SalvagePool[i]))))}",
                style.Label);
        else
            DrawPicks(context, debrief);

        if (debrief.Closed)
            return;
        GUILayout.Space(12);
        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        var label = _picks.Count == 0 ? "Close debrief" : $"Claim {_picks.Count} and close debrief";
        if (MenuButton.Draw(label, style.Button, GUILayout.Width(ActionWidth + 60), GUILayout.Height(40)))
            context.Run(() =>
            {
                OutfitDebrief.Close(_picks.ToList());
                _picks.Clear();
            });
        GUILayout.EndHorizontal();
    }

    private void DrawPicks(HubContext context, Debrief debrief)
    {
        var style = context.Style;
        GUILayout.Label($"Your share is {debrief.Picks} of {debrief.SalvagePool.Count} pieces; the rest goes to the employer. " +
                        $"Picked {_picks.Count} of {debrief.Picks}.", style.Label);
        for (var i = 0; i < debrief.SalvagePool.Count; i++)
        {
            var index = i;
            var picked = _picks.Contains(index);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Describe(debrief.SalvagePool[index]), picked ? style.Heading : style.Label);
            GUILayout.FlexibleSpace();
            GUI.enabled = picked || _picks.Count < debrief.Picks;
            // "#" keeps the debug channel's `gui click <label> [n]` from reading the number as a button index.
            if (MenuButton.Draw(picked ? $"Drop #{index}" : $"Pick #{index}", picked ? style.SelectedTab : style.Button, GUILayout.Width(160)))
                context.Run(() =>
                {
                    if (!_picks.Remove(index))
                        _picks.Add(index);
                });
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
    }

    private string Describe(Salvage salvage) => OutfitDebrief.Describe(salvage, _names!);

    private string Items(IEnumerable<string> items) =>
        string.Join(", ", items.GroupBy(item => item, StringComparer.OrdinalIgnoreCase).Select(g => $"{g.Count()}x {_names!(g.Key)}"));

    private static string Describe(UnitFateKind fate) => fate switch
    {
        UnitFateKind.Returned => "came back",
        UnitFateKind.Recovered => "totaled, recovered as a wreck",
        UnitFateKind.Lost => "totaled and lost",
        _ => fate.ToString()
    };

    private static string Describe(ContractEnding ending) =>
        ending == ContractEnding.Completed ? ContractsTab.Describe(ending) : $"failed, {ContractsTab.Describe(ending)}";
}
