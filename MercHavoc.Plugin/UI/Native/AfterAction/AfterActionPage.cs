using System;
using System.Linq;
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
///     per part and a repair button, or its job once repaired; under them, always in view, the pilots who flew
///     (<see cref="PilotFateRow" />). On the right the contract's reward and the salvage pool
///     as tiles to pick up to the share, each with its <see cref="HoverCard" /> (<see cref="StatCards" />), with each kind of chassis piece's count against a full set once the picks are claimed.
///     Chassis pieces of a variant are named by its designation (<see cref="ChassisBuilds.NameOf" />).
///     Under both, the button that claims the picks and closes the debrief. A pick changes its tile, the counts and that
///     button in place.
/// </summary>
internal sealed class AfterActionPage
{
    private const float PaneSpacing = 24f;
    private const float ActionWidth = 420f;

    private readonly SalvagePicks _picks;
    private readonly ILogger _logger;
    private readonly GameItems _items = GameItems.Load();
    // Brings the next upkeep up to date.
    private Action _showUpkeep = () => { };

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
        NativeWidgets.Header(column, $"After Action: {debrief.ContractName} for {debrief.EmployerName}, {MercText.Outcome(debrief.Ending)}");
        var row = NativeWidgets.Row(column, PaneSpacing);
        NativeWidgets.Layout(row).flexibleHeight = 1f;
        var left = HubRows.Pane(row, 1f, true);
        var repairs = NativeWidgets.Column(left);
        NativeWidgets.Layout(repairs).flexibleHeight = 1f;
        var pilots = NativeWidgets.Column(left);
        var salvage = HubRows.Pane(row, 1f, true);

        var confirm = NativeWidgets.Row(column, 0f, false);
        confirm.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperRight;
        var claim = NativeWidgets.Button(confirm, ClaimLabel, () => context.Run(() => OutfitDebrief.Close(_picks.Picked.ToList())));
        NativeWidgets.Layout(claim).preferredWidth = ActionWidth;

        Fill(repairs, "Repairs", () => BuildRepairs(repairs, context));
        Fill(pilots, "Pilots", () => BuildPilots(pilots, context));
        Fill(salvage, "Salvage",() => BuildSalvage(salvage, context, claim));
    }

    // Names what is given up while picks are left.
    private string ClaimLabel => _picks.Left <= 0 ? "Continue" : _picks.Picked.Count == 0 ? "Leave Without Salvage" : $"Claim {_picks.Picked.Count}, Leave {_picks.Left}";

    private void Fill(Transform pane, string title, Action build)
    {
        try
        {
            build();
        }
        catch (Exception e)
        {
            _logger.Error($"The after-action report's {title} pane failed to build", e);
            NativeWidgets.Clear(pane);
            NativeWidgets.SubHeader(pane, title);
            NativeWidgets.Label(pane, "This part failed to build; see the log.", NativeWidgets.RefusalColor);
        }
    }

    private void BuildRepairs(Transform pane, PageContext context)
    {
        var company = context.Company;
        NativeWidgets.SubHeader(pane, "Repairs");
        var table = StatTable.Create(pane);
        NativeWidgets.PropertyRow(table, "Funds", MercText.Scrip(company.Funds));
        if (EconomyRates.Upkeep is { } upkeepRates)
        {
            var row = NativeWidgets.PropertyRow(table, "Next Upkeep", "");
            var shortfall = NativeWidgets.Label(pane, "", NativeWidgets.RefusalColor);
            _showUpkeep = () =>
            {
                var upkeep = company.NextUpkeep(upkeepRates);
                row.SetItemProperty("Next Upkeep", $"{MercText.Scrip(upkeep.Amount)}, {MercText.DaysLeft(company.Date, upkeep.Due)}");
                shortfall.gameObject.SetActive(upkeep.WouldBankrupt);
                shortfall.text = upkeep.WouldBankrupt ? MercText.Shortfall(-upkeep.FundsAfter, upkeep.Due) : "";
            };
            _showUpkeep();
        }

        StatTable.Rows(table, [RepairRows.Berths(company)]);

        var list = NativeWidgets.ScrollList(pane);
        if (EconomyRates.Repair is not { } rates)
        {
            NativeWidgets.Label(list, "Economy rates unavailable; see the log.", NativeWidgets.RefusalColor);
            return;
        }

        var repairs = AfterActionReport.Repairs(company, company.Debrief!, rates, OutfitMarket.ItemPrice);
        if (repairs.Count == 0)
            NativeWidgets.Label(list, "None", NativeWidgets.MutedColor);
        foreach (var repair in repairs)
        {
            var wreck = repair.Fate == UnitFateKind.Recovered;
            NativeWidgets.Label(list, $"{repair.Unit}: {(wreck ? MercText.Fate(repair.Fate) : "damaged")}", wreck ? NativeWidgets.RefusalColor : null);
            SectionPicture.Large(list, _items, UnitDamage.Of(repair.Unit));
            if (repair.Job != null)
            {
                NativeWidgets.Label(list, MercText.State(company.StateOf(repair.Unit)), NativeWidgets.MutedColor);
            }
            else
            {
                StatTable.Rows(StatTable.Create(list), [.. RepairRows.Of(repair.Quote), RepairRows.Total(repair.Quote, company.Funds)]);
                var unitId = repair.Unit.Id;
                NativeWidgets.Layout(NativeWidgets.Button(NativeWidgets.Row(list, expandWidth: false),
                        $"Repair for {MercText.Scrip(repair.Quote.Cost)}, {MercText.Days(repair.Quote.Days)}",
                        () => context.Run(() => UnitRepairs.Repair(unitId)), company.RepairRefusalOf(repair.Unit, repair.Quote) == RepairRefusal.None))
                    .preferredWidth = ActionWidth;
            }

            NativeWidgets.Spacer(list, 6f);
        }
    }

    // The pilots who flew, under the repairs. A skill point changes its pilot's row and the upkeep, which has the wage, in place.
    private void BuildPilots(Transform pane, PageContext context)
    {
        if (PilotContent.Book is not { } book)
            return;
        var roster = context.Company.Pilots;
        var flown = _picks.Debrief.Pilots.Where(fate => roster.FindAny(fate.PilotId) != null).ToList();
        if (flown.Count == 0)
            return;

        NativeWidgets.SubHeader(pane, "Pilots");
        foreach (var fate in flown)
        {
            PilotFateRow row = null!;
            row = new PilotFateRow(pane, book.Faces, roster.FindAny(fate.PilotId)!, fate, skill => context.Change(() => OutfitPilots.Improve(fate.PilotId, skill), () =>
            {
                row.Show();
                _showUpkeep();
            }));
        }
    }

    private void BuildSalvage(Transform pane, PageContext context, Button claim)
    {
        var debrief = _picks.Debrief;
        var builds = OutfitDebrief.Builds();
        NativeWidgets.SubHeader(pane, "Salvage");
        if (debrief.Rewards.Count > 0)
            NativeWidgets.Label(pane, $"Contract Reward: {string.Join(", ", debrief.Rewards.Select(s => OutfitDebrief.Describe(s, builds)))}");

        var pool = debrief.SalvagePool.Count;
        if (pool == 0)
        {
            NativeWidgets.Label(pane, "Nothing to salvage", NativeWidgets.MutedColor);
            return;
        }

        if (debrief.Picks == 0)
        {
            NativeWidgets.Label(pane, "No salvage share", NativeWidgets.MutedColor);
            return;
        }

        var picked = NativeWidgets.Label(pane, "");
        var assembly = NativeWidgets.Column(pane);
        ShowCounts();

        var grid = NativeWidgets.TileGrid(NativeWidgets.ScrollList(pane), HubRows.TileColumns(context.Root, 0.5f, PaneSpacing));
        for (var i = 0; i < pool; i++)
        {
            var index = i;
            var salvage = debrief.SalvagePool[i];
            var piece = salvage.Kind == SalvageKind.ChassisPiece;
            var name = piece ? builds.NameOf(salvage.Piece) : _items.Name(salvage.Id);
            NativeTile tile = null!;
            tile = NativeWidgets.Tile(grid, _items.Find(salvage.Id), name, () => context.Change(() => _picks.Toggle(index), () =>
                {
                    tile.Selected(_picks.Contains(index));
                    ShowCounts();
                    NativeWidgets.SetLabel(claim, ClaimLabel);
                }))
                .Badge(piece ? "Piece" : null)
                .Selected(_picks.Contains(index));
            if (piece)
                StatCards.OfPiece(tile, context.Company, _items, builds, salvage.Piece, name);
            else
                StatCards.OfItem(tile, _items, salvage.Id);
        }

        // The picks made and each kind of chassis piece's count with them.
        void ShowCounts()
        {
            picked.text = $"Picked {Formats.Share(_picks.Picked.Count, debrief.Picks)}";
            NativeWidgets.Clear(assembly);
            var kinds = OutfitDebrief.Rules?.Salvage is { } rules ? _picks.Assembly(context.Company, rules).ToList() : [];
            foreach (var chassis in kinds)
                NativeWidgets.Label(assembly, $"{builds.NameOf(chassis.Piece)}: {Formats.Share(chassis.Total, chassis.Needed)}", chassis.Complete ? HubRows.IncomeColor : NativeWidgets.MutedColor);
            assembly.gameObject.SetActive(kinds.Count > 0);
        }
    }
}
