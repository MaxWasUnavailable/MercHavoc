using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Outfits;

/// <summary>Why an outfit ended.</summary>
public enum OutfitEndReason
{
    /// <summary>It couldn't pay its upkeep.</summary>
    Bankrupt,

    /// <summary>The player retired it.</summary>
    Retired
}

/// <summary>How and when an outfit ended. An ended outfit can be read but not played on.</summary>
public sealed record OutfitEnd(OutfitEndReason Reason, CalendarDate Date);

/// <summary>The outcome of letting days pass.</summary>
/// <param name="From">The date before.</param>
/// <param name="To">The date after; earlier than asked for if the outfit went bankrupt on the way.</param>
/// <param name="Charges">The upkeep charged on the way, oldest first.</param>
/// <param name="WentBankrupt">True if the outfit couldn't pay its upkeep and ended on <paramref name="To" />.</param>
public sealed record CalendarAdvance(CalendarDate From, CalendarDate To, IReadOnlyList<LedgerEntry> Charges, bool WentBankrupt);

/// <summary>The next month's upkeep as it stands today.</summary>
/// <param name="Due">The day it is charged: the first day of the next month.</param>
/// <param name="Amount">Scrip to pay for the current roster.</param>
/// <param name="Breakdown">A line describing the amount.</param>
/// <param name="FundsAfter">The funds once it is paid, if nothing else changes before then.</param>
public sealed record UpkeepForecast(CalendarDate Due, int Amount, string Breakdown, int FundsAfter)
{
    /// <summary>True if paying it would leave the funds negative, so the outfit would go bankrupt.</summary>
    public bool WouldBankrupt => FundsAfter < 0;
}

/// <summary>
///     An outfit's company: its calendar, its funds as a ledger, its roster and gear, and whether it has ended. Upkeep is
///     charged on each month rollover; an outfit whose funds are negative once upkeep is charged is bankrupt. Losing units
///     never ends an outfit; only bankruptcy or retirement do.
/// </summary>
public sealed class Company
{
    /// <summary>Restores a company from its parts.</summary>
    public Company(string scenarioId, CalendarDate date, IEnumerable<UnitSpec> units, IEnumerable<GearStock> gear, Ledger ledger, OutfitEnd? end)
    {
        ScenarioId = scenarioId;
        Date = date;
        Units = units.ToList();
        Gear = gear.ToList();
        Ledger = ledger;
        End = end;
    }

    /// <summary>Id of the starting scenario the outfit was founded with.</summary>
    public string ScenarioId { get; }

    /// <summary>Today's date on the outfit's calendar.</summary>
    public CalendarDate Date { get; private set; }

    /// <summary>The outfit's units; the first is the one it fields first.</summary>
    public IReadOnlyList<UnitSpec> Units { get; }

    /// <summary>Items in stock beyond what the units carry.</summary>
    public IReadOnlyList<GearStock> Gear { get; }

    /// <summary>Every change to the outfit's funds.</summary>
    public Ledger Ledger { get; }

    /// <summary>The funds in Scrip: the ledger's balance.</summary>
    public int Funds => Ledger.Balance;

    /// <summary>How the outfit ended, or null while it is running.</summary>
    public OutfitEnd? End { get; private set; }

    /// <summary>True once the outfit is bankrupt or retired.</summary>
    public bool HasEnded => End != null;

    /// <summary>The company of an outfit founded today with <paramref name="scenario" />.</summary>
    public static Company Found(StartingScenario scenario)
    {
        var ledger = new Ledger([]);
        ledger.Record(CalendarDate.First, LedgerEntryKind.Founding, scenario.StartingFunds, "Starting funds");
        return new Company(scenario.Id, CalendarDate.First, scenario.Units, scenario.Gear, ledger, null);
    }

    /// <summary>
    ///     Lets <paramref name="days" /> days pass, charging <paramref name="upkeep" /> on each month rollover. If the
    ///     outfit can't pay, it goes bankrupt on that day and the calendar stops there.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    public CalendarAdvance Advance(int days, UpkeepRates upkeep)
    {
        if (days < 1)
            throw new ArgumentOutOfRangeException(nameof(days), days, "At least one day must pass");
        RequireRunning();

        var from = Date;
        var target = Date.AddDays(days);
        var charges = new List<LedgerEntry>();
        while (Date.StartOfNextMonth().Day <= target.Day)
        {
            var monthEnded = Date.Month;
            var due = NextUpkeep(upkeep);
            Date = due.Due;
            charges.Add(Ledger.Record(Date, LedgerEntryKind.Upkeep, -due.Amount, $"Upkeep for month {monthEnded}: {due.Breakdown}"));
            if (Funds < 0)
            {
                End = new OutfitEnd(OutfitEndReason.Bankrupt, Date);
                return new CalendarAdvance(from, Date, charges, true);
            }
        }

        Date = target;
        return new CalendarAdvance(from, Date, charges, false);
    }

    /// <summary>The upkeep at <paramref name="upkeep" /> rates that falls due at the next month rollover.</summary>
    public UpkeepForecast NextUpkeep(UpkeepRates upkeep)
    {
        var (amount, breakdown) = upkeep.Monthly(Units);
        return new UpkeepForecast(Date.StartOfNextMonth(), amount, breakdown, Funds - amount);
    }

    /// <summary>Retires the outfit today.</summary>
    /// <exception cref="InvalidOperationException">The outfit has already ended.</exception>
    public void Retire()
    {
        RequireRunning();
        End = new OutfitEnd(OutfitEndReason.Retired, Date);
    }

    private void RequireRunning()
    {
        if (End != null)
            throw new InvalidOperationException($"The outfit has ended ({End.Reason} on {End.Date})");
    }
}
