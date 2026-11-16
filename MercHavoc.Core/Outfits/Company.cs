using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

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
///     An outfit's company: its calendar, its funds as a ledger, its units and the items it keeps in stock, and whether
///     it has ended. Upkeep is charged on each month rollover; an outfit whose funds are negative once upkeep is charged
///     is bankrupt. Losing units never ends an outfit; only bankruptcy or retirement do.
/// </summary>
public sealed class Company
{
    private readonly List<UnitInstance> _units;

    /// <summary>Restores a company from its parts. A <paramref name="selectedUnitId" /> of null selects the first unit.</summary>
    /// <exception cref="ArgumentException">Two units share an id, or the selected unit isn't among them.</exception>
    public Company(string scenarioId, CalendarDate date, IEnumerable<UnitInstance> units, int? selectedUnitId, Stock stock, Ledger ledger,
        OutfitEnd? end)
    {
        _units = units.ToList();
        if (_units.GroupBy(unit => unit.Id).FirstOrDefault(group => group.Count() > 1) is { } shared)
            throw new ArgumentException($"Unit id {shared.Key} is used more than once", nameof(units));

        ScenarioId = scenarioId;
        Date = date;
        Stock = stock;
        Ledger = ledger;
        End = end;
        SelectedUnit = selectedUnitId == null ? _units.FirstOrDefault() : Unit(selectedUnitId.Value);
    }

    /// <summary>Id of the starting scenario the outfit was founded with.</summary>
    public string ScenarioId { get; }

    /// <summary>Today's date on the outfit's calendar.</summary>
    public CalendarDate Date { get; private set; }

    /// <summary>The outfit's units, in the order they joined.</summary>
    public IReadOnlyList<UnitInstance> Units => _units;

    /// <summary>The unit the outfit fields and refits next, or null without units.</summary>
    public UnitInstance? SelectedUnit { get; private set; }

    /// <summary>The items in stock; items fitted to units are not counted here.</summary>
    public Stock Stock { get; }

    /// <summary>Every change to the outfit's funds.</summary>
    public Ledger Ledger { get; }

    /// <summary>The funds in Scrip: the ledger's balance.</summary>
    public int Funds => Ledger.Balance;

    /// <summary>How the outfit ended, or null while it is running.</summary>
    public OutfitEnd? End { get; private set; }

    /// <summary>True once the outfit is bankrupt or retired.</summary>
    public bool HasEnded => End != null;

    /// <summary>The company of an outfit founded today with <paramref name="scenario" />: its starter units numbered from 1, its gear in stock.</summary>
    public static Company Found(StartingScenario scenario)
    {
        var ledger = new Ledger([]);
        ledger.Record(CalendarDate.First, LedgerEntryKind.Founding, scenario.StartingFunds, "Starting funds");
        var units = scenario.Units.Select((spec, index) => UnitInstance.FromSpec(index + 1, spec));
        return new Company(scenario.Id, CalendarDate.First, units, null, new Stock(scenario.Gear), ledger, null);
    }

    /// <summary>The unit with id <paramref name="unitId" />.</summary>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public UnitInstance Unit(int unitId) =>
        _units.FirstOrDefault(unit => unit.Id == unitId) ?? throw new ArgumentException($"The outfit has no unit #{unitId}", nameof(unitId));

    /// <summary>Adds an undamaged unit of chassis <paramref name="chassis" /> with nothing fitted, numbered after the others.</summary>
    public UnitInstance AddUnit(string name, string chassis)
    {
        var unit = new UnitInstance(_units.Count == 0 ? 1 : _units.Max(u => u.Id) + 1, name, chassis, 1, UnitLoadout.Empty);
        _units.Add(unit);
        SelectedUnit ??= unit;
        return unit;
    }

    /// <summary>Takes the unit with id <paramref name="unitId" /> off the roster; its fitted items go with it.</summary>
    /// <exception cref="ArgumentException">The outfit has no such unit, or it is the selected unit.</exception>
    internal UnitInstance RemoveUnit(int unitId)
    {
        var unit = Unit(unitId);
        if (unit == SelectedUnit)
            throw new ArgumentException($"Unit {unit} is the selected unit", nameof(unitId));
        _units.Remove(unit);
        return unit;
    }

    /// <summary>Puts <paramref name="count" /> of <paramref name="item" /> in stock.</summary>
    public void AddStock(string item, int count)
    {
        if (count < 1)
            throw new ArgumentOutOfRangeException(nameof(count), count, "At least one item must be added");
        Stock.Add(item, count);
    }

    /// <summary>Makes the unit with id <paramref name="unitId" /> the one the outfit fields and refits next.</summary>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public void SelectUnit(int unitId) => SelectedUnit = Unit(unitId);

    /// <summary>
    ///     How many of <paramref name="item" /> can still be fitted while the unit <paramref name="unitId" /> is being
    ///     refitted to <paramref name="fitting" />: the stock, plus what the unit had fitted, minus what is fitted now.
    /// </summary>
    public int Available(int unitId, UnitLoadout fitting, string item) => Stock.Count(item) + Unit(unitId).Loadout.Count(item) - fitting.Count(item);

    /// <summary>
    ///     Refits the unit <paramref name="unitId" /> to <paramref name="loadout" />: fitted items are taken from stock and
    ///     removed ones returned to it. If any item is fitted or removed, the refit costs Scrip per item and then takes
    ///     its days, charging upkeep on month rollovers. A refit the stock can't cover is refused and changes nothing.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public RefitOutcome Refit(int unitId, UnitLoadout loadout, RefitRates rates, UpkeepRates upkeep)
    {
        RequireRunning();
        var unit = Unit(unitId);
        var change = LoadoutChange.Between(unit.Loadout, loadout);
        var shortfall = change.Fitted
            .Where(item => item.Count > Stock.Count(item.Item))
            .Select(item => item with { Count = item.Count - Stock.Count(item.Item) })
            .ToList();
        if (shortfall.Count > 0)
            return new RefitOutcome(unit, change, shortfall, 0, null);

        foreach (var item in change.Removed)
            Stock.Add(item.Item, item.Count);
        foreach (var item in change.Fitted)
            Stock.Add(item.Item, -item.Count);
        unit.Loadout = loadout;
        if (change.IsEmpty)
            return new RefitOutcome(unit, change, [], 0, null);

        var cost = rates.CostPerItem * change.ItemCount;
        if (cost > 0)
            Ledger.Record(Date, LedgerEntryKind.Refit, -cost,
                $"Refit of {unit.Name}: {change.Fitted.Sum(item => item.Count)} fitted, {change.Removed.Sum(item => item.Count)} removed");
        var advance = rates.Days > 0 ? Advance(rates.Days, upkeep) : null;
        return new RefitOutcome(unit, change, [], cost, advance);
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
        var (amount, breakdown) = upkeep.Monthly(_units);
        return new UpkeepForecast(Date.StartOfNextMonth(), amount, breakdown, Funds - amount);
    }

    /// <summary>Retires the outfit today.</summary>
    /// <exception cref="InvalidOperationException">The outfit has already ended.</exception>
    public void Retire()
    {
        RequireRunning();
        End = new OutfitEnd(OutfitEndReason.Retired, Date);
    }

    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    internal void RequireRunning()
    {
        if (End != null)
            throw new InvalidOperationException($"The outfit has ended ({End.Reason} on {End.Date})");
    }
}
