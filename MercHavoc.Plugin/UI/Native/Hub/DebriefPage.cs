using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.Units;
using MercHavoc.Plugin.UI.Hub;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's debrief of the last settled contract: pay and standing, what became of the units that deployed (with
///     their damage and a repair button) and the enemies destroyed; beside them the contract's reward, the units assembled
///     from pieces and the salvage pool as tiles. While the debrief is open, a tile is picked or dropped by pressing it,
///     up to the share, and "Claim" takes the picks and closes the debrief.
/// </summary>
internal sealed class DebriefPage : IHubPage
{
    /// <summary>The page's title.</summary>
    public const string PageTitle = "Debrief";

    private const float ActionWidth = 420f;
    private const float PaneSpacing = 24f;

    private readonly HashSet<int> _picks = [];
    private readonly ScrollMemory _pool = new();
    private string? _picksFor;
    private ItemLookup? _items;

    public string Title => PageTitle;

    public int Order => 40;

    public void Build(PageContext context)
    {
        if (context.Entered || _items == null)
        {
            _items = new ItemLookup();
            _pool.Forget();
        }

        if (context.Company.Debrief is not { } debrief)
        {
            NativeWidgets.Label(NativeWidgets.Column(context.Root), "No contract settled yet.", NativeWidgets.MutedColor);
            return;
        }

        if (_picksFor != debrief.ContractId)
        {
            _picks.Clear();
            _picksFor = debrief.ContractId;
        }

        var row = NativeWidgets.Row(context.Root, PaneSpacing);
        var left = HubRows.Pane(row, 1f);
        BuildSummary(left, debrief);
        BuildUnits(left, context, debrief);
        BuildSalvage(HubRows.Pane(row, 1f, true), context, debrief);
        _pool.Restore(context.Root);
    }

    private static void BuildSummary(Transform column, Debrief debrief)
    {
        NativeWidgets.Header(column, $"{debrief.ContractName} for {debrief.EmployerName}: {Describe(debrief.Ending)}");
        NativeWidgets.Label(column, $"Mission ended {HubText.Date(debrief.Date)}. Pay {HubText.Scrip(debrief.Pay)}" +
                                    $"{(debrief.Bonus > 0 ? $" ({HubText.Scrip(debrief.Bonus)} of it for bonus objectives)" : "")}, " +
                                    $"standing {debrief.StandingChange:+0;-0;0}.");
    }

    private void BuildUnits(Transform column, PageContext context, Debrief debrief)
    {
        var company = context.Company;
        NativeWidgets.Spacer(column, 8f);
        NativeWidgets.SubHeader(column, "Units");
        if (debrief.Units.Count == 0)
            NativeWidgets.Label(column, "No unit report.", NativeWidgets.MutedColor);
        foreach (var fate in debrief.Units)
        {
            NativeWidgets.Label(column, $"{fate.Name} (#{fate.UnitId}): {Describe(fate.Fate)}", fate.Fate == UnitFateKind.Returned ? null : NativeWidgets.RefusalColor);
            if (fate.ItemsLost.Count > 0)
                NativeWidgets.Label(column, $"Lost: {Items(fate.ItemsLost)}", NativeWidgets.MutedColor);
            if (fate.ItemsKept.Count > 0)
                NativeWidgets.Label(column, $"{(fate.Fate == UnitFateKind.Lost ? "Saved to stock" : "Survived")}: {Items(fate.ItemsKept)}", NativeWidgets.MutedColor);

            var unit = company.Units.FirstOrDefault(u => u.Id == fate.UnitId);
            if (unit == null)
                continue;
            var job = company.Timeline.JobOf(unit.Id);
            var quote = UnitRepairs.Quote(unit);
            NativeWidgets.Label(column, job != null ? $"In work until {HubText.Date(job.Completes)}."
                : quote is { IsEmpty: false } ? $"Damage: {UnitRepairs.Describe(quote)}" : "No damage.", NativeWidgets.MutedColor);
            if (job == null && quote is { IsEmpty: false })
                NativeWidgets.Layout(NativeWidgets.Button(NativeWidgets.Row(column, expandWidth: false), $"Repair {unit}",
                    () => context.Run(() => UnitRepairs.Repair(unit.Id)))).preferredWidth = ActionWidth;
            NativeWidgets.Spacer(column, 6f);
        }

        if (debrief.Kills.Count > 0)
            NativeWidgets.Label(column, $"Enemies destroyed: {string.Join(", ", debrief.Kills.GroupBy(k => k).Select(g => $"{g.Count()}x {g.Key}"))}");
    }

    private void BuildSalvage(Transform column, PageContext context, Debrief debrief)
    {
        NativeWidgets.Header(column, "Salvage");
        if (debrief.Rewards.Count > 0)
            NativeWidgets.Label(column, $"Contract reward: {string.Join(", ", debrief.Rewards.Select(Describe))}");
        if (debrief.Assembled.Count > 0)
            NativeWidgets.Label(column, $"Assembled from chassis pieces: {string.Join(", ", debrief.Assembled)} (stripped wrecks: repair and fit them before deploying)",
                HubRows.IncomeColor);

        if (debrief.SalvagePool.Count == 0)
            NativeWidgets.Label(column, debrief.Ending == ContractEnding.Completed ? "The destroyed enemies left nothing worth salvaging." : "No salvage from a failed contract.",
                NativeWidgets.MutedColor);
        else if (debrief.Closed)
            NativeWidgets.Label(column, $"Claimed: {(debrief.Claimed.Count == 0 ? "nothing" : string.Join(", ", debrief.Claimed.Select(i => Describe(debrief.SalvagePool[i]))))}");
        else
            BuildPool(column, context, debrief);

        if (debrief.Closed)
            return;
        var label = _picks.Count == 0 ? "Close debrief" : $"Claim {_picks.Count} and close debrief";
        NativeWidgets.Layout(NativeWidgets.Button(NativeWidgets.Row(column, expandWidth: false), label, () => context.Run(() =>
        {
            OutfitDebrief.Close(_picks.ToList());
            _picks.Clear();
        }))).preferredWidth = ActionWidth;
    }

    private void BuildPool(Transform column, PageContext context, Debrief debrief)
    {
        NativeWidgets.Label(column, $"Your share is {debrief.Picks} of {debrief.SalvagePool.Count} pieces; the rest goes to the employer. " +
                                    $"Picked {_picks.Count} of {debrief.Picks}; press a piece to pick or drop it.");
        var grid = NativeWidgets.TileGrid(_pool.List(column), HubRows.TileColumns(context.Root, 0.5f, PaneSpacing));
        for (var i = 0; i < debrief.SalvagePool.Count; i++)
        {
            var index = i;
            var salvage = debrief.SalvagePool[i];
            NativeWidgets.Tile(grid, _items!.Find(salvage.Id), _items.Name(salvage.Id), () => context.Run(() => TogglePick(debrief, index)))
                .Badge(salvage.Kind == SalvageKind.ChassisPiece ? "Piece" : null)
                .Selected(_picks.Contains(index));
        }
    }

    private void TogglePick(Debrief debrief, int index)
    {
        if (_picks.Remove(index))
            return;
        if (_picks.Count >= debrief.Picks)
            throw new InvalidOperationException($"Your share is {debrief.Picks} piece{(debrief.Picks == 1 ? "" : "s")}; drop one before picking another.");
        _picks.Add(index);
    }


    private string Describe(Salvage salvage) => OutfitDebrief.Describe(salvage, _items!.Name);

    private string Items(IEnumerable<string> items) =>
        string.Join(", ", items.GroupBy(item => item, StringComparer.OrdinalIgnoreCase).Select(g => $"{g.Count()}x {_items!.Name(g.Key)}"));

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
