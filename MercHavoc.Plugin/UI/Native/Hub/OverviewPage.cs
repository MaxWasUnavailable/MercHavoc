using System;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's overview: the balance, today's date, the next upkeep charge and the latest ledger entries, and beside
///     them the notoriety, the standing per faction and the latest settled contracts.
/// </summary>
internal sealed class OverviewPage : IHubPage
{
    private const int RecentEntries = 50;
    private const int RecentContracts = 5;
    private const float DayWidth = 80f;
    private const float AmountWidth = 110f;
    private const float NameWidth = 230f;
    private const float BandWidth = 90f;
    private const float CeilingWidth = 40f;
    private const float CardWidth = 110f;

    public string Title => "Overview";

    public int Order => 20;

    public StatusLine? Status(Company company) => HubStatus.Overview(company, EconomyRates.Upkeep);

    public void Build(PageContext context)
    {
        var row = NativeWidgets.Row(context.Root, 24f);
        BuildBalance(HubRows.Pane(row, 2f, true), context);
        BuildReputation(HubRows.Pane(row, 1f));
    }

    private static void BuildBalance(Transform column, PageContext context)
    {
        var company = context.Company;
        NativeWidgets.Header(column, $"Balance: {MercText.Scrip(company.Funds)}");
        var table = StatTable.Create(column);
        NativeWidgets.PropertyRow(table, "Today", MercText.Date(company.Date));
        if (EconomyRates.Upkeep is { } rates)
        {
            var upkeep = company.NextUpkeep(rates);
            NativeWidgets.PropertyRow(table, "Next Upkeep", $"{MercText.Scrip(upkeep.Amount)}, {MercText.Date(upkeep.Due)}, {MercText.DaysLeft(company.Date, upkeep.Due)}");
            NativeWidgets.PropertyRow(table, "Breakdown", upkeep.Breakdown);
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

    private static void BuildReputation(Transform column)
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
        Notoriety(column, book.Reputation);
        var standings = FactionStanding.Of(book.Reputation);
        for (var i = 0; i < standings.Count; i++)
            Standing(column, standings[i], book.Reputation.Rules.Standing.Cap, i < standings.Count / 2 ? HoverSide.Below : HoverSide.Above);

        NativeWidgets.Spacer(column, 8f);
        NativeWidgets.Header(column, "Recently Settled");
        if (book.History.Count == 0)
            NativeWidgets.Label(column, "None", NativeWidgets.MutedColor);
        foreach (var record in book.History.Reverse().Take(RecentContracts))
            HubRows.Line(column,
                $"{record.Name} for {record.EmployerName}: {MercText.Ending(record.Ending)}, {MercText.Scrip(record.Pay)}, {Changes(record)}",
                record.Success ? null : NativeWidgets.RefusalColor,
                new HubRows.Cell(MercText.Day(record.Date), DayWidth, NativeWidgets.MutedColor));
    }

    // A bar from 0 to the highest notoriety with a mark at each ceiling step, and the ceiling at its end.
    private static void Notoriety(Transform column, Reputation reputation)
    {
        var rules = reputation.Rules.Notoriety;
        var line = NativeWidgets.Row(column, 16f, false);
        HubRows.Add(line, new HubRows.Cell("Reputation", NameWidth));
        var bar = NativeWidgets.Bar(line, 0f, (float)reputation.Notoriety / rules.Max, NativeWidgets.SelectedColor,
            rules.Ceilings.Skip(1).Select(step => (float)step.From / rules.Max));
        HubRows.Add(line, new HubRows.Cell(Difficulties.Label(reputation.Ceiling), CeilingWidth, HubRows.ToneColor(Difficulties.Tone(reputation.Ceiling)), true));
        bar.name += " Reputation";
        HoverCard.Attach(bar.gameObject, "Reputation", card =>
        {
            NativeWidgets.Label(card, reputation.Notoriety.ToString());
            if (rules.NextCeiling(reputation.Notoriety) is { } next)
                NativeWidgets.Label(card, $"{Difficulties.Label(next.Difficulty)} at {next.From}", NativeWidgets.MutedColor);
        }, CardWidth, HoverSide.Below);
    }

    // The faction, its band's word and a bar from -cap to cap filled from its centre, with the number on a side where its
    // card covers only other bars.
    private static void Standing(Transform column, FactionStanding standing, int cap, HoverSide side)
    {
        var line = NativeWidgets.Row(column, 16f, false);
        HubRows.Add(line, new HubRows.Cell(standing.Name, NameWidth));
        var color = HubRows.ToneColor(standing.Tone);
        HubRows.Add(line, new HubRows.Cell(standing.Band, BandWidth, color));
        var bar = NativeWidgets.Bar(line, 0.5f, 0.5f + standing.Standing / (2f * cap), color ?? NativeWidgets.MutedColor, [0.5f]);
        bar.name += $" {standing.Name}";
        HoverCard.Attach(bar.gameObject, standing.Name, card => NativeWidgets.Label(card, MercText.Signed(standing.Standing), color), CardWidth, side);
    }

    private static string Changes(ContractRecord record) =>
        $"standing {MercText.Signed(record.StandingChange)}, reputation {MercText.Signed(record.NotorietyChange)}" +
        (record.Opposition is { } opposition ? $", {opposition.Name} {MercText.Signed(opposition.Change)}" : "");
}
