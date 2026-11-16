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
/// <param name="Completed">The jobs completed on the way, in completion order.</param>
/// <param name="Charges">The upkeep charged on the way, oldest first.</param>
/// <param name="WentBankrupt">True if the outfit couldn't pay its upkeep and ended on <paramref name="To" />.</param>
public sealed record CalendarAdvance(
    CalendarDate From,
    CalendarDate To,
    IReadOnlyList<ScheduledJob> Completed,
    IReadOnlyList<LedgerEntry> Charges,
    bool WentBankrupt);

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
///     An outfit's company: its calendar and timeline of jobs, its funds as a ledger, its units and the items it keeps
///     in stock, and whether it has ended. Time passes through <see cref="Advance" />, which resolves the timeline's
///     events in date order: jobs complete on their day, and upkeep is charged on each month rollover, after the jobs
///     completing that day. An outfit whose funds are negative once upkeep is charged is bankrupt. Losing units never
///     ends an outfit; only bankruptcy or retirement do.
/// </summary>
public sealed class Company
{
    private readonly List<UnitInstance> _units;

    /// <summary>
    ///     Restores a company from its parts. A <paramref name="selectedUnitId" /> of null selects the first unit; a
    ///     <paramref name="nextUnitId" /> of null numbers the next unit after the highest id among the units.
    /// </summary>
    /// <exception cref="ArgumentException">
    ///     Two units share an id, the next unit id isn't above every unit's, or the selected unit or a unit a job holds
    ///     isn't among the units.
    /// </exception>
    public Company(string scenarioId, CalendarDate date, IEnumerable<UnitInstance> units, int? selectedUnitId, int? nextUnitId, Stock stock,
        Ledger ledger, Timeline timeline, OutfitEnd? end)
    {
        _units = units.ToList();
        if (_units.GroupBy(unit => unit.Id).FirstOrDefault(group => group.Count() > 1) is { } shared)
            throw new ArgumentException($"Unit id {shared.Key} is used more than once", nameof(units));
        var highest = _units.Count == 0 ? 0 : _units.Max(unit => unit.Id);
        NextUnitId = nextUnitId ?? highest + 1;
        if (NextUnitId <= highest)
            throw new ArgumentException($"The next unit id {NextUnitId} must be above the highest unit id {highest}", nameof(nextUnitId));
        if (timeline.Jobs.FirstOrDefault(job => _units.All(unit => unit.Id != job.UnitId)) is { } orphan)
            throw new ArgumentException($"A job holds unit #{orphan.UnitId}, which the outfit doesn't have", nameof(timeline));

        ScenarioId = scenarioId;
        Date = date;
        Stock = stock;
        Ledger = ledger;
        Timeline = timeline;
        End = end;
        SelectedUnit = selectedUnitId == null ? _units.FirstOrDefault() : Unit(selectedUnitId.Value);
    }

    /// <summary>Id of the starting scenario the outfit was founded with.</summary>
    public string ScenarioId { get; }

    /// <summary>Today's date on the outfit's calendar.</summary>
    public CalendarDate Date { get; private set; }

    /// <summary>The outfit's units, in the order they joined.</summary>
    public IReadOnlyList<UnitInstance> Units => _units;

    /// <summary>The id the next unit gets. Ids are never reused, even after the unit that had one is gone.</summary>
    public int NextUnitId { get; private set; }

    /// <summary>The unit the outfit fields and refits next, or null without units.</summary>
    public UnitInstance? SelectedUnit { get; private set; }

    /// <summary>The items in stock; items fitted to units are not counted here.</summary>
    public Stock Stock { get; }

    /// <summary>Every change to the outfit's funds.</summary>
    public Ledger Ledger { get; }

    /// <summary>The jobs in work.</summary>
    public Timeline Timeline { get; }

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
        return new Company(scenario.Id, CalendarDate.First, units, null, null, new Stock(scenario.Gear), ledger, new Timeline([]), null);
    }

    /// <summary>The unit with id <paramref name="unitId" />.</summary>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public UnitInstance Unit(int unitId) =>
        _units.FirstOrDefault(unit => unit.Id == unitId) ?? throw new ArgumentException($"The outfit has no unit #{unitId}", nameof(unitId));

    /// <summary>Adds an undamaged unit of chassis <paramref name="chassis" /> with nothing fitted, numbered <see cref="NextUnitId" />.</summary>
    public UnitInstance AddUnit(string name, string chassis)
    {
        var unit = new UnitInstance(NextUnitId++, name, chassis, 1, UnitLoadout.Empty);
        _units.Add(unit);
        SelectedUnit ??= unit;
        return unit;
    }

    /// <summary>Takes the unit with id <paramref name="unitId" /> off the roster; its fitted items go with it.</summary>
    /// <exception cref="ArgumentException">The outfit has no such unit, or it is the selected unit or in work.</exception>
    internal UnitInstance RemoveUnit(int unitId)
    {
        var unit = Unit(unitId);
        if (unit == SelectedUnit)
            throw new ArgumentException($"Unit {unit} is the selected unit", nameof(unitId));
        if (Timeline.JobOf(unitId) != null)
            throw new ArgumentException($"Unit {unit} is in work", nameof(unitId));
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

    /// <summary>Records the condition of the weapon sections of the unit <paramref name="unitId" />, replacing what it had.</summary>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public void RecordSections(int unitId, IEnumerable<SectionCondition> sections) => Unit(unitId).Sections = sections.ToList();

    /// <summary>
    ///     How many of <paramref name="item" /> can still be fitted while the unit <paramref name="unitId" /> is being
    ///     refitted to <paramref name="fitting" />: the stock, plus what the unit had fitted, minus what is fitted now.
    /// </summary>
    public int Available(int unitId, UnitLoadout fitting, string item) => Stock.Count(item) + Unit(unitId).Loadout.Count(item) - fitting.Count(item);

    /// <summary>
    ///     Refits the unit <paramref name="unitId" /> to <paramref name="loadout" />: fitted items are taken from stock and
    ///     removed ones returned to it. If any item is fitted or removed, the refit costs Scrip per item and the unit is
    ///     in work for the refit's days, as a job on the timeline. Moving items between mounts is free and takes no time.
    ///     A refit that fits or removes items is refused, changing nothing, while the unit is in work, when the stock
    ///     lacks items, when the funds don't cover it, or when the engineering bay has no room for another job.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public RefitOutcome Refit(int unitId, UnitLoadout loadout, RefitRates rates, EngineeringBay bay)
    {
        RequireRunning();
        var unit = Unit(unitId);
        var change = LoadoutChange.Between(unit.Loadout, loadout);
        if (change.IsEmpty)
        {
            unit.Loadout = loadout;
            return new RefitOutcome(unit, change, RefitRefusal.None, [], 0, null);
        }

        var cost = rates.CostPerItem * change.ItemCount;
        var shortfall = change.Fitted
            .Where(item => item.Count > Stock.Count(item.Item))
            .Select(item => item with { Count = item.Count - Stock.Count(item.Item) })
            .ToList();
        var refusal = Timeline.JobOf(unitId) != null ? RefitRefusal.UnitInWork
            : shortfall.Count > 0 ? RefitRefusal.StockShortfall
            : cost > Funds ? RefitRefusal.InsufficientFunds
            : rates.Days > 0 && Timeline.Jobs.Count >= bay.ParallelJobs ? RefitRefusal.BaysBusy
            : RefitRefusal.None;
        if (refusal != RefitRefusal.None)
            return new RefitOutcome(unit, change, refusal, refusal == RefitRefusal.StockShortfall ? shortfall : [], cost, null);

        foreach (var item in change.Removed)
            Stock.Add(item.Item, item.Count);
        foreach (var item in change.Fitted)
            Stock.Add(item.Item, -item.Count);
        unit.Loadout = loadout;
        if (cost > 0)
            Ledger.Record(Date, LedgerEntryKind.Refit, -cost,
                $"Refit of {unit.Name}: {change.Fitted.Sum(item => item.Count)} fitted, {change.Removed.Sum(item => item.Count)} removed");

        RefitJob? job = null;
        if (rates.Days > 0)
        {
            job = new RefitJob(unitId, Date, Date.AddDays(rates.Days), change);
            Timeline.Schedule(job);
        }

        return new RefitOutcome(unit, change, RefitRefusal.None, [], cost, job);
    }

    /// <summary>
    ///     Lets <paramref name="days" /> days pass, resolving the timeline's events in date order: jobs complete on
    ///     their day, and <paramref name="upkeep" /> is charged on each month rollover after that day's jobs. If the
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
        var completed = new List<ScheduledJob>();
        var charges = new List<LedgerEntry>();
        while (true)
        {
            var due = NextUpkeep(upkeep);
            var next = Timeline.NextCompletion is { } completion && completion.Day < due.Due.Day ? completion : due.Due;
            if (next.Day > target.Day)
                break;

            var monthEnded = Date.Month;
            Date = next;
            completed.AddRange(Timeline.CompleteDue(Date));
            if (Date != due.Due)
                continue;

            charges.Add(Ledger.Record(Date, LedgerEntryKind.Upkeep, -due.Amount, $"Upkeep for month {monthEnded}: {due.Breakdown}"));
            if (Funds < 0)
            {
                End = new OutfitEnd(OutfitEndReason.Bankrupt, Date);
                return new CalendarAdvance(from, Date, completed, charges, true);
            }
        }

        Date = target;
        return new CalendarAdvance(from, Date, completed, charges, false);
    }

    /// <summary>Lets days pass until the next event on the timeline (<see cref="Upcoming" />) and resolves every event of that day.</summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    public CalendarAdvance WaitUntilNextEvent(UpkeepRates upkeep)
    {
        RequireRunning();
        return Advance(Upcoming(upkeep)[0].Date.Day - Date.Day, upkeep);
    }

    /// <summary>
    ///     The events ahead, in the order <see cref="Advance" /> resolves them: each job's completion and the next
    ///     upkeep at <paramref name="upkeep" /> rates for the current roster. The upkeep is always there, so the list
    ///     is never empty.
    /// </summary>
    public IReadOnlyList<TimelineEvent> Upcoming(UpkeepRates upkeep)
    {
        var upkeepDue = new UpkeepDue(NextUpkeep(upkeep));
        return Timeline.Jobs.Select(job => (TimelineEvent)new JobCompletion(job))
            .Append(upkeepDue)
            .OrderBy(e => e.Date.Day)
            .ToList();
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
