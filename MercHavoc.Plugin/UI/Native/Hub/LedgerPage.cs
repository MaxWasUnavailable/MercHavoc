using System;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Hub;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's ledger: the balance, today's date, the next upkeep charge and the latest ledger entries, and beside
///     them the standing per employer and the latest settled contracts.
/// </summary>
internal sealed class LedgerPage : IHubPage
{
    private const int RecentEntries = 50;
    private const int RecentContracts = 5;
    private const float DayWidth = 80f;
    private const float AmountWidth = 110f;
    private const float StandingWidth = 50f;

    private readonly ScrollMemory _entries = new();

    public string Title => "Ledger";

    public int Order => 20;

    public void Build(PageContext context)
    {
        if (context.Entered)
            _entries.Forget();

        var row = NativeWidgets.Row(context.Root, 24f);
        BuildBalance(HubRows.Pane(row, 2f, true), context);
        BuildContracts(HubRows.Pane(row, 1f));

        _entries.Restore(context.Root);
    }

    private void BuildBalance(Transform column, PageContext context)
    {
        var company = context.Company;
        NativeWidgets.Header(column, $"Balance: {HubText.Scrip(company.Funds)}");
        NativeWidgets.PropertyRow(column, "Today", HubText.Date(company.Date));
        if (EconomyRates.Upkeep is { } rates)
        {
            var upkeep = company.NextUpkeep(rates);
            NativeWidgets.PropertyRow(column, "Next upkeep", $"{HubText.Scrip(upkeep.Amount)}, {HubText.Date(upkeep.Due)}, {HubText.DaysLeft(company.Date, upkeep.Due)}");
            NativeWidgets.PropertyRow(column, "Upkeep for", upkeep.Breakdown);
            if (upkeep.WouldBankrupt)
                NativeWidgets.Label(column, $"The funds don't cover it: the outfit goes bankrupt unless it earns {HubText.Scrip(-upkeep.FundsAfter)} first.",
                    NativeWidgets.RefusalColor);
        }
        else
        {
            NativeWidgets.Label(column, "Upkeep due: unknown, the economy rates are unavailable; see the log.", NativeWidgets.RefusalColor);
        }

        NativeWidgets.Spacer(column, 8f);
        NativeWidgets.SubHeader(column, "Recent entries");
        var list = _entries.List(column);
        foreach (var entry in company.Ledger.Recent(RecentEntries))
            HubRows.Line(list, entry.Description, null,
                new HubRows.Cell($"Day {entry.Date.Day}", DayWidth, NativeWidgets.MutedColor),
                new HubRows.Cell(HubText.Signed(entry.Amount), AmountWidth, HubRows.AmountColor(entry.Amount), true));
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
        var standing = EmployerStanding.Of(book);
        if (standing.Count == 0)
            NativeWidgets.Label(column, "No standing with any employer yet.", NativeWidgets.MutedColor);
        foreach (var employer in standing)
            HubRows.Line(column, employer.Name, null,
                new HubRows.Cell($"{employer.Standing:+0;-0;0}", StandingWidth, HubRows.AmountColor(employer.Standing), true));

        NativeWidgets.Spacer(column, 8f);
        NativeWidgets.Header(column, "Recently settled");
        if (book.History.Count == 0)
            NativeWidgets.Label(column, "No contracts settled yet.", NativeWidgets.MutedColor);
        foreach (var record in book.History.Reverse().Take(RecentContracts))
            HubRows.Line(column,
                $"{record.Name} for {record.EmployerName}: {ContractsTab.Describe(record.Ending)}, {HubText.Scrip(record.Pay)}, standing {record.StandingChange:+0;-0;0}",
                record.Success ? null : NativeWidgets.RefusalColor,
                new HubRows.Cell($"Day {record.Date.Day}", DayWidth, NativeWidgets.MutedColor));
    }
}
