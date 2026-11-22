using System;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native.Hub;
using MercHavoc.Plugin.Units;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native.AfterAction;

/// <summary>
///     The after-action report's content for one open debrief. On the left the outfit's funds and next upkeep, and each
///     deployed unit that came back damaged or as a wreck with its chassis picture tinted by its damage, its repair quote
///     per part and a repair button, or its job once repaired. On the right the contract's reward, the units it
///     assembled, and the salvage pool as tiles to pick up to the share, with what the picked chassis pieces assemble.
///     Chassis pieces of a variant are named by its designation (<see cref="ChassisBuilds.NameOf" />).
///     Under both, the button that claims the picks and closes the debrief.
/// </summary>
internal sealed class AfterActionPage
{
    private const float PaneSpacing = 24f;
    private const float ActionWidth = 420f;

    private readonly SalvagePicks _picks;
    private readonly ILogger _logger;
    private readonly GameItems _items = GameItems.Load();

    public AfterActionPage(Debrief debrief, ILogger logger)
    {
        _picks = new SalvagePicks(debrief);
        _logger = logger;
    }

    /// <summary>The contract the report is for.</summary>
    public string ContractId => _picks.Debrief.ContractId;

    /// <summary>
    ///     Builds the report into the context's root. The confirm button is built before the panes are filled, and a pane
    ///     that fails is logged and replaced by a notice, so the report can always be closed.
    /// </summary>
    public void Build(PageContext context)
    {
        var debrief = _picks.Debrief;
        var column = NativeWidgets.Column(context.Root, 12f);
        NativeWidgets.Header(column, $"After action: {debrief.ContractName} for {debrief.EmployerName}, {MercText.Outcome(debrief.Ending)}");
        var row = NativeWidgets.Row(column, PaneSpacing);
        NativeWidgets.Layout(row).flexibleHeight = 1f;
        var repairs = HubRows.Pane(row, 1f, true);
        var salvage = HubRows.Pane(row, 1f, true);

        var confirm = NativeWidgets.Row(column, 0f, false);
        confirm.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperRight;
        var label = _picks.Picked.Count == 0 ? "Continue" : $"Claim {_picks.Picked.Count} and continue";
        NativeWidgets.Layout(NativeWidgets.Button(confirm, label, () => context.Run(() => OutfitDebrief.Close(_picks.Picked.ToList()))))
            .preferredWidth = ActionWidth;

        Fill(repairs, "Repairs", () => BuildRepairs(repairs, context));
        Fill(salvage, "Salvage", () => BuildSalvage(salvage, context));
    }

    private void Fill(Transform pane, string title, Action build)
    {
        try
        {
            build();
        }
        catch (Exception e)
        {
            _logger.Error($"The after-action report's {title} pane failed to build", e);
            for (var i = pane.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(pane.GetChild(i).gameObject);
            NativeWidgets.SubHeader(pane, title);
            NativeWidgets.Label(pane, "This part failed to build; see the log.", NativeWidgets.RefusalColor);
        }
    }

    private void BuildRepairs(Transform pane, PageContext context)
    {
        var company = context.Company;
        NativeWidgets.SubHeader(pane, "Repairs");
        NativeWidgets.PropertyRow(pane, "Funds", MercText.Scrip(company.Funds));
        if (EconomyRates.Upkeep is { } upkeepRates)
        {
            var upkeep = company.NextUpkeep(upkeepRates);
            NativeWidgets.PropertyRow(pane, "Next upkeep", $"{MercText.Scrip(upkeep.Amount)}, {MercText.DaysLeft(company.Date, upkeep.Due)}");
            if (upkeep.WouldBankrupt)
                NativeWidgets.Label(pane, $"The funds don't cover it: the outfit goes bankrupt unless it earns {MercText.Scrip(-upkeep.FundsAfter)} first.",
                    NativeWidgets.RefusalColor);
        }

        var list = NativeWidgets.ScrollList(pane);
        if (EconomyRates.Repair is not { } rates)
        {
            NativeWidgets.Label(list, "Repairs are unavailable: the economy rates are unavailable; see the log.", NativeWidgets.RefusalColor);
            return;
        }

        var repairs = AfterActionReport.Repairs(company, company.Debrief!, rates, OutfitMarket.ItemPrice);
        if (repairs.Count == 0)
            NativeWidgets.Label(list, "No unit came back damaged.", NativeWidgets.MutedColor);
        foreach (var repair in repairs)
        {
            var wreck = repair.Fate == UnitFateKind.Recovered;
            NativeWidgets.Label(list, $"{repair.Unit}: {(wreck ? MercText.Fate(repair.Fate) : "came back damaged")}", wreck ? NativeWidgets.RefusalColor : null);
            SectionPicture.Large(list, _items, UnitDamage.Of(repair.Unit));
            if (repair.Job != null)
            {
                NativeWidgets.Label(list, $"{MercText.State(company.StateOf(repair.Unit))}.", NativeWidgets.MutedColor);
            }
            else
            {
                foreach (var line in repair.Quote.Lines)
                    NativeWidgets.PropertyRow(list, Formats.Capitalised(SectionNames.Display(line.Part)), $"{MercText.Scrip(line.Cost)}, {MercText.Days(line.Days)}");
                var unitId = repair.Unit.Id;
                NativeWidgets.Layout(NativeWidgets.Button(NativeWidgets.Row(list, expandWidth: false),
                        $"Repair for {MercText.Scrip(repair.Quote.Cost)}, {MercText.Days(repair.Quote.Days)}",
                        () => context.Run(() => UnitRepairs.Repair(unitId))))
                    .preferredWidth = ActionWidth;
            }

            NativeWidgets.Spacer(list, 6f);
        }
    }

    private void BuildSalvage(Transform pane, PageContext context)
    {
        var debrief = _picks.Debrief;
        var builds = OutfitDebrief.Builds();
        NativeWidgets.SubHeader(pane, "Salvage");
        if (debrief.Rewards.Count > 0)
            NativeWidgets.Label(pane, $"Contract reward: {string.Join(", ", debrief.Rewards.Select(s => OutfitDebrief.Describe(s, builds)))}");
        if (debrief.Assembled.Count > 0)
            NativeWidgets.Label(pane, $"Assembled from chassis pieces: {string.Join(", ", debrief.Assembled)} (stripped wrecks: repair and fit them in the Unit Bay)",
                HubRows.IncomeColor);

        var pool = debrief.SalvagePool.Count;
        if (pool == 0)
        {
            NativeWidgets.Label(pane, debrief.Ending == ContractEnding.Completed ? "The destroyed enemies left nothing worth salvaging." : "No salvage from a failed contract.",
                NativeWidgets.MutedColor);
            return;
        }

        if (debrief.Picks == 0)
        {
            NativeWidgets.Label(pane, $"No salvage share in this contract: the employer takes all {Pieces(pool)}.", NativeWidgets.MutedColor);
            return;
        }

        NativeWidgets.Label(pane, $"Your share is {debrief.Picks} of {Pieces(pool)}; the rest goes to the employer. " +
                                  $"Picked {_picks.Picked.Count} of {debrief.Picks}: press a piece to pick or drop it.");
        if (OutfitDebrief.Rules?.Salvage is { } rules)
            foreach (var chassis in _picks.Assembly(context.Company, rules))
                NativeWidgets.Label(pane, Describe(chassis, builds), chassis.Units > 0 ? HubRows.IncomeColor : NativeWidgets.MutedColor);

        var grid = NativeWidgets.TileGrid(NativeWidgets.ScrollList(pane), HubRows.TileColumns(context.Root, 0.5f, PaneSpacing));
        for (var i = 0; i < pool; i++)
        {
            var index = i;
            var salvage = debrief.SalvagePool[i];
            var name = salvage.Kind == SalvageKind.ChassisPiece ? builds.NameOf(salvage.Piece) : _items.Name(salvage.Id);
            NativeWidgets.Tile(grid, _items.Find(salvage.Id), name, () => context.Run(() => _picks.Toggle(index)))
                .Badge(salvage.Kind == SalvageKind.ChassisPiece ? "Piece" : null)
                .Selected(_picks.Contains(index));
        }
    }

    // "Badger G-2 pieces: 1 in stock and 2 picked, 3 make a unit: claiming assembles 1 unit."
    private static string Describe(ChassisAssembly chassis, ChassisBuilds builds) =>
        $"{builds.NameOf(chassis.Piece)} pieces: {chassis.InStock} in stock and {chassis.Picked} picked, {chassis.Needed} make a unit: " +
        (chassis.Units > 0 ? $"claiming assembles {chassis.Units} unit{(chassis.Units == 1 ? "" : "s")}." : $"{chassis.Missing} more needed.");

    private static string Pieces(int count) => count == 1 ? "1 piece" : $"{count} pieces";
}
