using System;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Reputations;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's ledger: the balance, today's date, the next upkeep charge and the latest ledger entries, and beside
///     them the standing per faction and the latest settled contracts.
/// </summary>
internal sealed class LedgerPage : IHubPage
{
    private const int RecentEntries = 50;
    private const int RecentContracts = 5;
    private const float DayWidth = 80f;
    private const float AmountWidth = 110f;
    private const float StandingWidth = 50f;

    public string Title => "Ledger";

    public int Order => 20;

    public void Build(PageContext context)
    {
        var row = NativeWidgets.Row(context.Root, 24f);
        BuildBalance(HubRows.Pane(row, 2f, true), context);
        BuildContracts(HubRows.Pane(row, 1f));
    }

    private static void BuildBalance(Transform column, PageContext context)
    {
        var company = context.Company;
        NativeWidgets.Header(column, $"Balance: {MercText.Scrip(company.Funds)}");
        NativeWidgets.PropertyRow(column, "Today", MercText.Date(company.Date));
        if (EconomyRates.Upkeep is { } rates)
        {
            var upkeep = company.NextUpkeep(rates);
            NativeWidgets.PropertyRow(column, "Next Upkeep", $"{MercText.Scrip(upkeep.Amount)}, {MercText.Date(upkeep.Due)}, {MercText.DaysLeft(company.Date, upkeep.Due)}");
            NativeWidgets.PropertyRow(column, "Breakdown", upkeep.Breakdown);
            if (upkeep.WouldBankrupt)
                NativeWidgets.Label(column, MercText.Shortfall(-upkeep.FundsAfter, upkeep.Due), NativeWidgets.RefusalColor);
        }
        else
        {
            NativeWidgets.Label(column, "Economy rates unavailable; see the log.", NativeWidgets.RefusalColor);
        }

        NativeWidgets.Spacer(column, 8f);
        NativeWidgets.SubHeader(column, "Recent Entries");
        var list = NativeWidgets.ScrollList(column);
        foreach (var entry in company.Ledger.Recent(RecentEntries))
            HubRows.Line(list, entry.Description, null,
                new HubRows.Cell(MercText.Day(entry.Date), DayWidth, NativeWidgets.MutedColor),
                new HubRows.Cell(MercText.Signed(entry.Amount), AmountWidth, HubRows.AmountColor(entry.Amount), true));
    }

    private static void BuildContracts(Transform column)
    {
        ContractBook book;
        try
        {
            book = OutfitContracts.Book();
        }
        catch (InvalidOperationException e)
        {
            NativeWidgets.Header(column, "Standing");
            NativeWidgets.Label(column, e.Message, NativeWidgets.RefusalColor);
            return;
        }

        NativeWidgets.Header(column, "Standing");
        var standing = FactionStanding.Of(book.Reputation);
        if (standing.Count == 0)
            NativeWidgets.Label(column, "None", NativeWidgets.MutedColor);
        foreach (var faction in standing)
            HubRows.Line(column, faction.Name, null,
                new HubRows.Cell(MercText.Signed(faction.Standing), StandingWidth, HubRows.AmountColor(faction.Standing), true));

        NativeWidgets.Spacer(column, 8f);
        NativeWidgets.Header(column, "Recently Settled");
        if (book.History.Count == 0)
            NativeWidgets.Label(column, "None", NativeWidgets.MutedColor);
        foreach (var record in book.History.Reverse().Take(RecentContracts))
            HubRows.Line(column,
                $"{record.Name} for {record.EmployerName}: {MercText.Ending(record.Ending)}, {MercText.Scrip(record.Pay)}, standing {MercText.Signed(record.StandingChange)}",
                record.Success ? null : NativeWidgets.RefusalColor,
                new HubRows.Cell(MercText.Day(record.Date), DayWidth, NativeWidgets.MutedColor));
    }
}
