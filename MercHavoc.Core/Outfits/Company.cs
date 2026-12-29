using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;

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
/// <param name="Installed">The installations and repairs in the base completed on the way, in completion order.</param>
/// <param name="Charges">The upkeep charged on the way, oldest first.</param>
/// <param name="WentBankrupt">True if the outfit couldn't pay its upkeep and ended on <paramref name="To" />.</param>
/// <param name="Restock">The first market restock on the way, or null if none came or the stock has never been drawn.</param>
public sealed record CalendarAdvance(
    CalendarDate From,
    CalendarDate To,
    IReadOnlyList<ScheduledJob> Completed,
    IReadOnlyList<InstallationDone> Installed,
    IReadOnlyList<LedgerEntry> Charges,
    bool WentBankrupt,
    CalendarDate? Restock = null)
{
    /// <summary>These days and those of <paramref name="next" />, which follow them.</summary>
    internal CalendarAdvance Then(CalendarAdvance next) => new(From, next.To, [.. Completed, .. next.Completed], [.. Installed, .. next.Installed],
        [.. Charges, .. next.Charges], next.WentBankrupt, Restock ?? next.Restock);

    /// <summary>What happened on the way as timeline events, by day; on one day the jobs, then the installations, the upkeep and the restock.</summary>
    public IReadOnlyList<TimelineEvent> Resolved()
    {
        var restock = Restock is { } day ? new TimelineEvent[] { new MarketRestock(day) } : [];
        return Completed.Select(job => (TimelineEvent)new JobCompletion(job))
            .Concat(Installed)
            .Concat(Charges.Select(charge => new UpkeepCharge(charge)))
            .Concat(restock)
            .OrderBy(e => e.Date.Day)
            .ToList();
    }
}

/// <summary>The next month's upkeep as it stands today.</summary>
/// <param name="Due">The day it is charged: the first day of the next month.</param>
/// <param name="Amount">Scrip to pay for the current units and pilots and the base with what is installed by then.</param>
/// <param name="Breakdown">A line describing the amount.</param>
/// <param name="FundsAfter">The funds once it is paid, if nothing else changes before then.</param>
public sealed record UpkeepForecast(CalendarDate Due, int Amount, string Breakdown, int FundsAfter)
{
    /// <summary>True if paying it would leave the funds negative, so the outfit would go bankrupt.</summary>
    public bool WouldBankrupt => FundsAfter < 0;
}

/// <summary>
///     An outfit's company: its calendar and timeline of jobs, its funds as a ledger, its units, the items and chassis
///     pieces it keeps in stock, the debrief of its last contract, its settings, its base, its pilots, and whether it has ended. Time
///     passes through <see cref="Advance" />, which resolves the timeline's events in date order: jobs and the base's
///     installations complete on their day, and upkeep is charged on each month rollover, after what completes that day.
///     An outfit whose funds are negative once upkeep is charged is bankrupt. Losing units never ends an outfit; only
///     bankruptcy or retirement do.
/// </summary>
public sealed class Company
{
    private readonly List<UnitInstance> _units;

    /// <summary>
    ///     Restores a company from its parts; <paramref name="foundingSeed" /> is the seed its start was drawn with, and
    ///     <paramref name="market" /> the market's stock as it last saw it (an undrawn one without),
    ///     <paramref name="settings" /> its settings (none without), <paramref name="outfitBase" /> its base (one
    ///     without sections if left out), and <paramref name="pilots" /> its pilots (none without). What the base has in work
    ///     for today or earlier is fitted.
    /// </summary>
    /// <exception cref="ArgumentException">
    ///     Two units share an id, the next unit id isn't above every unit's, or a unit a job holds isn't among the units.
    /// </exception>
    public Company(string scenarioId, CalendarDate date, IEnumerable<UnitInstance> units, int nextUnitId, Stock stock,
        Ledger ledger, Timeline timeline, OutfitEnd? end, ChassisPieceStock chassisPieces, Debrief? debrief, long foundingSeed = 0,
        MarketStock? market = null, OutfitSettings? settings = null, OutfitBase? outfitBase = null, PilotRoster? pilots = null)
    {
        _units = units.ToList();
        if (_units.GroupBy(unit => unit.Id).FirstOrDefault(group => group.Count() > 1) is { } shared)
            throw new ArgumentException($"Unit id {shared.Key} is used more than once", nameof(units));
        var highest = _units.Count == 0 ? 0 : _units.Max(unit => unit.Id);
        NextUnitId = nextUnitId;
        if (NextUnitId <= highest)
            throw new ArgumentException($"The next unit id {NextUnitId} must be above the highest unit id {highest}", nameof(nextUnitId));
        if (timeline.Jobs.FirstOrDefault(job => _units.All(unit => unit.Id != job.UnitId)) is { } orphan)
            throw new ArgumentException($"A job holds unit #{orphan.UnitId}, which the outfit doesn't have", nameof(timeline));

        ScenarioId = scenarioId;
        FoundingSeed = foundingSeed;
        Date = date;
        Stock = stock;
        Ledger = ledger;
        Timeline = timeline;
        End = end;
        ChassisPieces = chassisPieces;
        Debrief = debrief;
        Market = market ?? MarketStock.Undrawn();
        Settings = settings ?? new OutfitSettings();
        Base = outfitBase ?? new OutfitBase(BaseCatalog.Empty);
        Base.CompleteDue(date);
        Pilots = pilots ?? new PilotRoster();
    }

    /// <summary>Id of the starting scenario the outfit was founded with.</summary>
    public string ScenarioId { get; }

    /// <summary>The seed the starting scenario's picks were drawn with when the outfit was founded (<see cref="StartingScenario.Roll" />).</summary>
    public long FoundingSeed { get; }

    /// <summary>Today's date on the outfit's calendar.</summary>
    public CalendarDate Date { get; private set; }

    /// <summary>The outfit's units, in the order they joined.</summary>
    public IReadOnlyList<UnitInstance> Units => _units;

    /// <summary>The units with something to repair that aren't in work.</summary>
    public IEnumerable<UnitInstance> AwaitingRepair => _units.Where(unit => RepairQuote.IsNeeded(unit) && Timeline.JobOf(unit.Id) == null);

    /// <summary>The id the next unit gets. Ids are never reused, even after the unit that had one is gone.</summary>
    public int NextUnitId { get; private set; }

    /// <summary>The most units the outfit fields in one squad, the main unit included.</summary>
    public int SquadLimit => Base.SquadLimit;

    /// <summary>The days between the market's restocks: the outfit's setting, which the base shortens; at least 1.</summary>
    /// <exception cref="InvalidOperationException">The outfit has no restock interval among its settings.</exception>
    public int RestockInterval() => Base.RestockDays(Settings.Whole(Economy.Market.RestockDaysSetting));

    /// <summary>The items in stock; items fitted to units are not counted here.</summary>
    public Stock Stock { get; }

    /// <summary>The chassis pieces in stock, counted per chassis and variant.</summary>
    public ChassisPieceStock ChassisPieces { get; }

    /// <summary>The debrief of the last settled contract, or null before the first.</summary>
    public Debrief? Debrief { get; internal set; }

    /// <summary>The market's stock as the outfit last saw it.</summary>
    public MarketStock Market { get; }

    /// <summary>The outfit's settings, which the rules they belong to read.</summary>
    public OutfitSettings Settings { get; }

    /// <summary>The outfit's base, which sets the squad limit and the berths for units in work.</summary>
    public OutfitBase Base { get; }

    /// <summary>The outfit's pilots, the ones it lost and the candidates for hire.</summary>
    public PilotRoster Pilots { get; }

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

    /// <summary>
    ///     The company of an outfit founded today with <paramref name="scenario" />, its picks drawn with
    ///     <paramref name="seed" />: its starter units numbered from 1, its gear in stock, the
    ///     <paramref name="settings" /> chosen for it (none without), a base with the starts of
    ///     <paramref name="baseCatalog" /> and the scenario's damaged sections, and the scenario's pilots, drawn from
    ///     <paramref name="pilotBook" /> with the seed (none without).
    /// </summary>
    /// <exception cref="InvalidOperationException">A pick has too few options to draw from.</exception>
    public static Company Found(StartingScenario scenario, BaseCatalog baseCatalog, long seed = 0, OutfitSettings? settings = null, PilotBook? pilotBook = null)
    {
        var roll = scenario.Roll(seed);
        var ledger = new Ledger([]);
        ledger.Record(CalendarDate.First, LedgerEntryKind.Founding, scenario.StartingFunds, "Starting funds");
        var units = roll.Units.Select((spec, index) => UnitInstance.FromSpec(index + 1, spec)).ToList();
        return new Company(scenario.Id, CalendarDate.First, units, units.Count + 1, new Stock(roll.Gear), ledger,
            new Timeline([]), null, new ChassisPieceStock([]), null, seed, settings: settings,
            outfitBase: new OutfitBase(baseCatalog, damaged: roll.Damaged), pilots: FoundingPilots(scenario, seed, pilotBook));
    }

    // The founding pilots are drawn as those of restock 0, which no market restock is.
    private static PilotRoster FoundingPilots(StartingScenario scenario, long seed, PilotBook? book)
    {
        var roster = new PilotRoster();
        if (book == null)
            return roster;
        var random = StockDraw.Random(seed, 0, HiringList.Sequence);
        foreach (var skills in scenario.Pilots)
            roster.Add(book.Draw(random, skills, roster.FamilyNames()), CalendarDate.First);
        return roster;
    }

    /// <summary>The unit with id <paramref name="unitId" />.</summary>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public UnitInstance Unit(int unitId) =>
        _units.FirstOrDefault(unit => unit.Id == unitId) ?? throw new ArgumentException($"The outfit has no unit #{unitId}", nameof(unitId));

    /// <summary>
    ///     Whether <paramref name="unit" /> can deploy: in work while the timeline holds a job of it, else a wreck while it
    ///     is wrecked, else ready.
    /// </summary>
    public UnitState StateOf(UnitInstance unit) =>
        Timeline.JobOf(unit.Id) is { } job ? new UnitState(UnitReadiness.InWork, job)
        : unit.Wrecked ? new UnitState(UnitReadiness.Wreck, null)
        : new UnitState(UnitReadiness.Ready, null);

    /// <summary>
    ///     Adds an undamaged unit of chassis <paramref name="chassis" />, numbered <see cref="NextUnitId" />, with
    ///     <paramref name="loadout" /> fitted (nothing without one), built as <paramref name="variant" /> with its
    ///     <paramref name="changes" /> if given.
    /// </summary>
    public UnitInstance AddUnit(string name, string chassis, UnitLoadout? loadout = null, string? variant = null, ChassisChanges? changes = null)
    {
        var unit = new UnitInstance(NextUnitId++, name, chassis, 1, loadout ?? UnitLoadout.Empty, variant: variant, changes: changes);
        _units.Add(unit);
        return unit;
    }

    /// <summary>
    ///     Gives the unit with id <paramref name="unitId" /> the nickname <paramref name="text" /> (<see cref="UnitNickname" />);
    ///     an empty one restores its default name.
    /// </summary>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public UnitInstance Rename(int unitId, string? text)
    {
        var unit = Unit(unitId);
        unit.Rename(text);
        return unit;
    }

    /// <summary>
    ///     Hires the candidate at <paramref name="index" /> of the hiring list for the fee in <paramref name="rules" />, who
    ///     joins today. Refused, changing nothing, when the funds don't cover the fee.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The list has no such candidate.</exception>
    public HireOutcome Hire(int index, PilotRules rules)
    {
        RequireRunning();
        if (index < 0 || index >= Pilots.Hiring.Candidates.Count)
            throw new ArgumentOutOfRangeException(nameof(index), index, "The hiring list has no such candidate");
        var candidate = Pilots.Hiring.Candidates[index];
        var fee = rules.FeeOf(candidate.Skills);
        if (fee > Funds)
            return new HireOutcome(candidate, fee, HireRefusal.InsufficientFunds, null);

        Pilots.Hiring.Take(index);
        if (fee > 0)
            Ledger.Record(Date, LedgerEntryKind.Hiring, -fee, $"Hired {candidate.Name}");
        return new HireOutcome(candidate, fee, HireRefusal.None, Pilots.Add(candidate, Date));
    }

    /// <summary>Lets the pilot <paramref name="pilotId" /> go at once and for free; they aren't among the lost.</summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    /// <exception cref="ArgumentException">The outfit has no such pilot.</exception>
    public Pilot Dismiss(int pilotId)
    {
        RequireRunning();
        return Pilots.Remove(pilotId);
    }

    /// <summary>
    ///     Spends a skill point of the pilot <paramref name="pilotId" /> to raise <paramref name="skill" /> by a level.
    ///     Refused, changing nothing, as <see cref="Pilot.Refusal" /> tells.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    /// <exception cref="ArgumentException">The outfit has no such pilot.</exception>
    public ImproveRefusal Improve(int pilotId, PilotSkill skill)
    {
        RequireRunning();
        return Pilots.Get(pilotId).Improve(skill);
    }

    /// <summary>
    ///     Gives the pilot <paramref name="pilotId" /> the callsign <paramref name="text" /> (<see cref="UnitNickname" />); an
    ///     empty one restores the default callsign. The pilot's name stays.
    /// </summary>
    /// <exception cref="ArgumentException">The outfit has no such pilot.</exception>
    public Pilot RenamePilot(int pilotId, string? text)
    {
        var pilot = Pilots.Get(pilotId);
        pilot.Rename(text);
        return pilot;
    }

    /// <summary>Moves the pilot <paramref name="pilotId" />, killed today in <paramref name="unit" />, to the lost.</summary>
    /// <exception cref="ArgumentException">The outfit has no such pilot.</exception>
    public LostPilot LosePilot(int pilotId, string unit) => Pilots.Lose(pilotId, Date, unit);

    /// <summary>Adds a pilot with <paramref name="skills" />, drawn from <paramref name="book" />, for free; a development aid.</summary>
    public Pilot AddPilot(PilotSkills skills, PilotBook book) =>
        Pilots.Add(book.Draw(StockDraw.Random(FoundingSeed, Pilots.NextId, "added pilots"), skills, Pilots.FamilyNames(Pilots.Hiring.Candidates)), Date);

    /// <summary>Gives the pilot <paramref name="pilotId" /> a skill point, as a development aid; false if the skills have no room for it.</summary>
    /// <exception cref="ArgumentException">The outfit has no such pilot.</exception>
    public bool GrantSkillPoint(int pilotId) => Pilots.Get(pilotId).GrantSkillPoint();

    /// <summary>Takes the unit with id <paramref name="unitId" /> off the roster; its fitted items go with it.</summary>
    /// <exception cref="ArgumentException">The outfit has no such unit, or it is in work.</exception>
    internal UnitInstance RemoveUnit(int unitId)
    {
        var unit = Unit(unitId);
        if (Timeline.JobOf(unitId) != null)
            throw new ArgumentException($"Unit {unit} is in work", nameof(unitId));
        _units.Remove(unit);
        return unit;
    }

    /// <summary>Takes the totaled unit <paramref name="unitId" /> off the roster with its fitted items.</summary>
    /// <exception cref="ArgumentException">The outfit has no such unit, or it is in work.</exception>
    internal void LoseUnit(int unitId)
    {
        var unit = Unit(unitId);
        if (Timeline.JobOf(unitId) != null)
            throw new ArgumentException($"Unit {unit} is in work", nameof(unitId));
        _units.Remove(unit);
    }

    /// <summary>Makes the unit <paramref name="unitId" /> a wreck at no more than <paramref name="condition" />.</summary>
    internal void Wreck(int unitId, double condition)
    {
        var unit = Unit(unitId);
        unit.Condition = Math.Min(unit.Condition, condition);
        unit.Wrecked = true;
    }

    /// <summary>
    ///     Assembles a stripped unit from one full set of the pieces of <paramref name="piece" /> in stock
    ///     (<see cref="SalvageRules.PiecesFor" /> of its chassis), as <paramref name="builds" /> has it: a bare build of the
    ///     pieces' variant, named after it, with its changed mounts, traits and locked items and nothing else fitted; else
    ///     the plain chassis, named after it, with nothing fitted. A stripped unit is a wreck at the rules' condition.
    ///     Assembly is free and immediate; it is refused, changing nothing, while the stock holds less than a full set.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    public AssemblyOutcome Assemble(ChassisPiece piece, SalvageRules rules, ChassisBuilds builds)
    {
        RequireRunning();
        var needed = rules.PiecesFor(piece.Chassis);
        var inStock = ChassisPieces.Count(piece);
        if (inStock < needed)
            return new AssemblyOutcome(piece, inStock, needed, null);

        ChassisPieces.Add(piece, -needed);
        var unit = builds.VariantOf(piece) is { } variant
            ? AddUnit(variant.Name, variant.Chassis, variant.Changes.Locked, variant.Id, variant.Changes)
            : AddUnit(builds.ChassisName(piece.Chassis), piece.Chassis);
        Wreck(unit.Id, rules.StrippedCondition);
        return new AssemblyOutcome(piece, inStock, needed, unit);
    }

    /// <summary>Puts <paramref name="count" /> of <paramref name="item" /> in stock.</summary>
    public void AddStock(string item, int count)
    {
        if (count < 1)
            throw new ArgumentOutOfRangeException(nameof(count), count, "At least one item must be added");
        Stock.Add(item, count);
    }

    /// <summary>
    ///     Records the hull health the unit <paramref name="unitId" /> has left, a fraction of full, as its condition,
    ///     rounded down to a tenth of a percent and at least that.
    /// </summary>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    internal void RecordHull(int unitId, double hull) => Unit(unitId).Condition = Math.Min(1, Math.Max(0.001, Percentages.ToTenth(hull)));

    /// <summary>
    ///     Records the condition of the weapon sections of the unit <paramref name="unitId" />, replacing what it had. A
    ///     section recorded again keeps the locked items it was waiting to have restored, which only its repair clears.
    /// </summary>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public void RecordSections(int unitId, IEnumerable<SectionCondition> sections)
    {
        var unit = Unit(unitId);
        var locked = unit.Sections.Where(s => s.LockedItems.Count > 0).ToDictionary(s => s.Section, s => s.LockedItems);
        unit.Sections = sections
            .Select(s => s.LockedItems.Count == 0 && locked.TryGetValue(s.Section, out var items) ? s with { LockedItems = items } : s)
            .ToList();
    }

    /// <summary>
    ///     How many of <paramref name="item" /> can still be fitted while the unit <paramref name="unitId" /> is being
    ///     refitted to <paramref name="fitting" />: the stock, plus what the unit had fitted, minus what is fitted now.
    /// </summary>
    public int Available(int unitId, UnitLoadout fitting, string item) => Stock.Count(item) + Unit(unitId).Loadout.Count(item) - fitting.Count(item);

    /// <summary>
    ///     Refits the unit <paramref name="unitId" /> to <paramref name="loadout" />: fitted items are taken from stock and
    ///     removed ones returned to it. If any item is fitted or removed, the refit costs Scrip per item and the unit is
    ///     in work for the refit's days, as a job on the timeline. Moving items between mounts is free and takes no time.
    ///     A refit that doesn't keep the unit's locked items on their mounts, or fits a weapon on a removed mount, is refused. A refit that fits or removes
    ///     items is also refused while the unit is in work, when the stock lacks items, when the funds don't cover it, or
    ///     when every berth of the base is taken. A refused refit changes nothing.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public RefitOutcome Refit(int unitId, UnitLoadout loadout, RefitRates rates)
    {
        RequireRunning();
        var unit = Unit(unitId);
        var change = LoadoutChange.Between(unit.Loadout, loadout);
        if (!unit.Changes.Keeps(loadout))
            return new RefitOutcome(unit, change, RefitRefusal.LockedItems, [], 0, null);
        if (unit.Changes.FillsRemovedMount(loadout))
            return new RefitOutcome(unit, change, RefitRefusal.RemovedMount, [], 0, null);
        if (change.IsEmpty)
        {
            unit.Loadout = loadout;
            return new RefitOutcome(unit, change, RefitRefusal.None, [], 0, null);
        }

        var cost = rates.CostOf(change);
        var refusal = RefitRefusalOf(unit, change, cost, rates.Days);
        if (refusal != RefitRefusal.None)
            return new RefitOutcome(unit, change, refusal, refusal == RefitRefusal.StockShortfall ? Shortfall(change) : [], cost, null);

        foreach (var item in change.Removed)
            Stock.Add(item.Item, item.Count);
        foreach (var item in change.Fitted)
            Stock.Add(item.Item, -item.Count);
        unit.Loadout = loadout;
        if (cost > 0)
            Ledger.Record(Date, LedgerEntryKind.Refit, -cost,
                $"Refit of {unit}: {change.Fitted.Sum(item => item.Count)} fitted, {change.Removed.Sum(item => item.Count)} removed");

        RefitJob? job = null;
        if (rates.Days > 0)
        {
            job = new RefitJob(unitId, Date, Date.AddDays(rates.Days), change);
            Timeline.Schedule(job);
        }

        return new RefitOutcome(unit, change, RefitRefusal.None, [], cost, job);
    }

    /// <summary>
    ///     Why <see cref="Refit" /> would refuse <paramref name="change" /> on <paramref name="unit" /> now, at
    ///     <paramref name="cost" /> and <paramref name="days" /> in work, or <see cref="RefitRefusal.None" />. Locked items
    ///     and removed mounts are not looked at.
    /// </summary>
    public RefitRefusal RefitRefusalOf(UnitInstance unit, LoadoutChange change, int cost, int days) =>
        change.IsEmpty ? RefitRefusal.None
        : Timeline.JobOf(unit.Id) != null ? RefitRefusal.UnitInWork
        : Shortfall(change).Count > 0 ? RefitRefusal.StockShortfall
        : cost > Funds ? RefitRefusal.InsufficientFunds
        : days > 0 && BerthsFull ? RefitRefusal.BaysBusy
        : RefitRefusal.None;

    // The items a change fits beyond what is in stock.
    private IReadOnlyList<GearStock> Shortfall(LoadoutChange change) =>
        change.Fitted
            .Where(item => item.Count > Stock.Count(item.Item))
            .Select(item => item with { Count = item.Count - Stock.Count(item.Item) })
            .ToList();

    /// <summary>How many of the base's berths have a unit in work.</summary>
    public int BusyBerths => Math.Min(Timeline.Jobs.Count, Base.Berths);

    /// <summary>True while every berth of the base has a unit in work, so no other can go into work.</summary>
    public bool BerthsFull => Timeline.Jobs.Count >= Base.Berths;

    /// <summary>
    ///     Repairs the unit <paramref name="unitId" />: its damaged sections and hull are restored, and a wreck can deploy
    ///     again once done. It costs the quote's Scrip (<see cref="RepairQuote.For" />), and the unit is in work for the
    ///     quote's days as a job on the timeline. A repair is refused, changing nothing, while the unit is in work, while
    ///     items on its destroyed sections haven't rolled for survival (<see cref="Debriefing.RollItemsAtRisk" />), when
    ///     it has nothing to repair, when the funds don't cover it, or when every berth of the base is taken.
    /// </summary>
    /// <remarks>Locked items on destroyed sections are priced by <paramref name="itemPrice" />.</remarks>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    /// <exception cref="ArgumentException">The outfit has no such unit.</exception>
    public RepairOutcome Repair(int unitId, RepairRates rates, Func<string, int>? itemPrice = null)
    {
        RequireRunning();
        var unit = Unit(unitId);
        var quote = RepairQuote.For(unit, rates, itemPrice);
        var refusal = Debriefing.HasItemsAtRisk(unit) && Timeline.JobOf(unitId) == null ? RepairRefusal.ItemsAtRisk : RepairRefusalOf(unit, quote);
        if (refusal != RepairRefusal.None)
            return new RepairOutcome(unit, quote, refusal, null);

        var parts = quote.Lines.Select(line => line.Part).ToList();
        if (quote.Cost > 0)
            Ledger.Record(Date, LedgerEntryKind.Repair, -quote.Cost, $"Repair of {unit}: {string.Join(", ", parts.Select(SectionNames.Display))}");
        unit.Sections = [];
        unit.Condition = 1;
        unit.Wrecked = false;

        RepairJob? job = null;
        if (quote.Days > 0)
        {
            job = new RepairJob(unitId, Date, Date.AddDays(quote.Days), parts);
            Timeline.Schedule(job);
        }

        return new RepairOutcome(unit, quote, RepairRefusal.None, job);
    }

    /// <summary>
    ///     Why <see cref="Repair" /> would refuse <paramref name="unit" /> now at <paramref name="quote" />, or
    ///     <see cref="RepairRefusal.None" />, once the items on its destroyed sections have rolled for survival.
    /// </summary>
    public RepairRefusal RepairRefusalOf(UnitInstance unit, RepairQuote quote) =>
        Timeline.JobOf(unit.Id) != null ? RepairRefusal.UnitInWork
        : quote.IsEmpty ? RepairRefusal.NothingToRepair
        : quote.Cost > Funds ? RepairRefusal.InsufficientFunds
        : quote.Days > 0 && BerthsFull ? RepairRefusal.BaysBusy
        : RepairRefusal.None;

    /// <summary>Why <see cref="Install" /> would refuse <paramref name="entry" /> in <paramref name="section" /> now, or <see cref="InstallRefusal.None" />.</summary>
    public InstallRefusal InstallRefusalOf(BaseSection section, BaseEntry entry) =>
        Base.Refusal(section, entry) is var refusal and not InstallRefusal.None ? refusal
        : entry.Price > Funds ? InstallRefusal.InsufficientFunds
        : InstallRefusal.None;

    /// <summary>
    ///     Installs the entry <paramref name="entryId" /> in the section <paramref name="sectionId" /> of the base. It costs
    ///     the entry's price, and the section is in work for the entry's days; what is fitted stays in effect until the
    ///     entry replaces it. Installations take no berth, and each section has its own. An installation is refused,
    ///     changing nothing, when the entry is fitted, while the section is in work or damaged, for a level that isn't the
    ///     next one, or when the funds don't cover it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    /// <exception cref="ArgumentException">The base has no such section or entry.</exception>
    public InstallOutcome Install(string sectionId, string entryId)
    {
        RequireRunning();
        var (section, entry) = Base.Find(sectionId, entryId);
        var cost = entry.Price;
        var refusal = InstallRefusalOf(section, entry);
        if (refusal != InstallRefusal.None)
            return new InstallOutcome(section, entry, refusal, cost, null);

        if (cost > 0)
            Ledger.Record(Date, LedgerEntryKind.Base, -cost, $"Upgrade: {entry.Label}");
        BaseInstallation? work = null;
        ChangeBase(Date, () => work = Base.Install(section, entry, Date));
        return new InstallOutcome(section, entry, InstallRefusal.None, cost, work);
    }

    /// <summary>Why <see cref="RepairSection" /> would refuse <paramref name="section" /> now, or <see cref="SectionRepairRefusal.None" />.</summary>
    public SectionRepairRefusal RepairRefusalOf(BaseSection section) =>
        Base.RepairRefusal(section) is var refusal and not SectionRepairRefusal.None ? refusal
        : section.RepairPrice > Funds ? SectionRepairRefusal.InsufficientFunds
        : SectionRepairRefusal.None;

    /// <summary>
    ///     Repairs the damaged section <paramref name="sectionId" /> of the base: it costs the section's repair price, and the
    ///     section is in work, without a berth, for its repair days. What is fitted stays in effect. Refused, changing
    ///     nothing, for a section that isn't damaged, while it is being repaired, or when the funds don't cover it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    /// <exception cref="ArgumentException">The base has no such section.</exception>
    public SectionRepairOutcome RepairSection(string sectionId)
    {
        RequireRunning();
        var section = Base.Find(sectionId);
        var refusal = RepairRefusalOf(section);
        if (refusal != SectionRepairRefusal.None)
            return new SectionRepairOutcome(section, refusal, section.RepairPrice, null);

        if (section.RepairPrice > 0)
            Ledger.Record(Date, LedgerEntryKind.Base, -section.RepairPrice, $"Repair: {section.Label}");
        BaseInstallation? work = null;
        ChangeBase(Date, () => work = Base.Repair(section, Date));
        return new SectionRepairOutcome(section, refusal, section.RepairPrice, work);
    }

    /// <summary>
    ///     Takes the section <paramref name="sectionId" /> of the base down a level, or its module out
    ///     (<see cref="OutfitBase.TakeDownOf" />), at once and without a refund. Units in work stay in work, even beyond the
    ///     berths left. Refused, changing nothing, for a section that is damaged, empty or at its start, and while it is in
    ///     work.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    /// <exception cref="ArgumentException">The base has no such section.</exception>
    public TakeDown TakeDown(string sectionId)
    {
        RequireRunning();
        var section = Base.Find(sectionId);
        var takeDown = Base.TakeDownOf(section);
        if (takeDown.Succeeded)
            ChangeBase(Date, () => Base.TakeDown(section));
        return takeDown;
    }

    /// <summary>
    ///     Fits the entry <paramref name="entryId" /> in the section <paramref name="sectionId" /> of the base at once and for
    ///     free, whatever is fitted there, and ends the section's work. For testing.
    /// </summary>
    /// <exception cref="ArgumentException">The base has no such section or entry.</exception>
    /// <exception cref="InvalidOperationException">The section is damaged.</exception>
    public void Fit(string sectionId, string entryId)
    {
        if (Base.IsDamaged(sectionId))
            throw new InvalidOperationException($"The section '{sectionId}' is damaged");
        ChangeBase(Date, () => Base.Fit(sectionId, entryId));
    }

    /// <summary>
    ///     Completes the installation or repair in the section <paramref name="sectionId" /> of the base at once; false if none
    ///     is in work. For testing.
    /// </summary>
    public bool CompleteWork(string sectionId)
    {
        if (Base.InstallationIn(sectionId) is not { } work)
            return false;
        ChangeBase(Date, () => Base.Complete(work));
        return true;
    }

    // Makes a change to the base today. The restocks up to the day settled keep the offers and the interval of before it,
    // later ones up to today its offers, and those after today its interval.
    private void ChangeBase(CalendarDate settled, Action change)
    {
        if (Market.RestockDay == 0)
        {
            change();
            return;
        }

        Market.ComeTo(settled, RestockInterval(), Base.AddedOffers);
        change();
        Market.ComeTo(Date, Market.RestockDays, Base.AddedOffers);
        Market.Reschedule(Date, RestockInterval());
    }

    /// <summary>
    ///     Lets <paramref name="days" /> days pass, resolving the timeline's events in date order: jobs and then the base's
    ///     installations complete on their day, and <paramref name="upkeep" /> is charged on each month rollover after
    ///     them. The market's restocks come last on their day. If the outfit can't pay, it goes bankrupt on that day and
    ///     the calendar stops there.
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
        var installed = new List<InstallationDone>();
        var charges = new List<LedgerEntry>();
        CalendarDate? restock = null;
        while (true)
        {
            var due = NextUpkeep(upkeep);
            var next = new[] { due.Due, Timeline.NextCompletion, Base.Upcoming.FirstOrDefault()?.Date }.OfType<CalendarDate>().OrderBy(date => date.Day).First();
            if (next.Day > target.Day)
                break;

            var monthEnded = Date.Month;
            Date = next;
            completed.AddRange(Timeline.CompleteDue(Date));
            if (Base.Upcoming.FirstOrDefault()?.Date == Date)
            {
                restock ??= RestockSince(from);
                ChangeBase(Date.AddDays(-1), () => installed.AddRange(Base.CompleteDue(Date)));
            }

            if (Date != due.Due)
                continue;

            charges.Add(Ledger.Record(Date, LedgerEntryKind.Upkeep, -due.Amount, $"Upkeep for month {monthEnded}: {due.Breakdown}"));
            if (Funds < 0)
            {
                End = new OutfitEnd(OutfitEndReason.Bankrupt, Date);
                return new CalendarAdvance(from, Date, completed, installed, charges, true, restock ?? RestockSince(from));
            }
        }

        Date = target;
        return new CalendarAdvance(from, Date, completed, installed, charges, false, restock ?? RestockSince(from));
    }

    /// <summary>
    ///     Lets up to <paramref name="days" /> days pass as <see cref="Advance" /> does, one at a time, until
    ///     <paramref name="stops" /> holds after one of them or the outfit is bankrupt. The same days bring the same as at once.
    ///     <paramref name="stops" /> is asked after each day, the last one too, but not after that of a bankruptcy.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    public CalendarAdvance AdvanceDaily(int days, UpkeepRates upkeep, Func<bool> stops)
    {
        var passed = Advance(1, upkeep);
        for (var day = 1; !passed.WentBankrupt && !stops() && day < days; day++)
            passed = passed.Then(Advance(1, upkeep));
        return passed;
    }

    /// <summary>The key of the last encounter whose changes the company has (<see cref="Apply" />), or null for none.</summary>
    public string? LastEncounter { get; internal set; }

    /// <summary>
    ///     Applies what <paramref name="answered" /> changes here, unless it was before: funds, hulls, the stock and days that
    ///     pass, charging <paramref name="upkeep" />. Returns true if it did.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    public bool Apply(AnsweredEncounter answered, UpkeepRates upkeep)
    {
        if (answered.Key == LastEncounter)
            return false;

        RequireRunning();
        LastEncounter = answered.Key;
        foreach (var change in answered.Changes)
        {
            switch (change.Kind)
            {
                case EncounterChangeKind.Scrip:
                    Ledger.Record(Date, LedgerEntryKind.Encounter, change.Amount, answered.Title, answered.Key);
                    break;
                case EncounterChangeKind.Hull when _units.Any(unit => unit.Id == change.Unit):
                    RecordHull(change.Unit, change.Hull);
                    break;
                case EncounterChangeKind.Item:
                    AddStock(change.Id!, change.Amount);
                    break;
                case EncounterChangeKind.Piece:
                    ChassisPieces.Add(new ChassisPiece(change.Id!), change.Amount);
                    break;
            }
        }

        if (answered.Changes.Where(change => change.Kind == EncounterChangeKind.Days).Sum(change => change.Amount) is > 0 and var days)
            Advance(days, upkeep);
        return true;
    }

    // The first market restock after from, up to today; null if none came or the stock has never been drawn.
    private CalendarDate? RestockSince(CalendarDate from) => Market.NextRestock(from) is { } restock && restock.Day <= Date.Day ? restock : null;

    /// <summary>Lets days pass until the next event on the timeline (<see cref="Upcoming" />) and resolves every event of that day.</summary>
    /// <exception cref="InvalidOperationException">The outfit has ended.</exception>
    public CalendarAdvance WaitUntilNextEvent(UpkeepRates upkeep)
    {
        RequireRunning();
        return Advance(DaysUntilNextEvent(upkeep), upkeep);
    }

    /// <summary>The days <see cref="WaitUntilNextEvent" /> lets pass: those until the first of the <see cref="Upcoming" /> events.</summary>
    public int DaysUntilNextEvent(UpkeepRates upkeep) => Upcoming(upkeep)[0].Date.Day - Date.Day;

    /// <summary>
    ///     The first upkeep at <paramref name="upkeep" /> rates that <see cref="Advance" /> would charge over
    ///     <paramref name="days" /> days and the funds wouldn't cover, so the outfit would go bankrupt on its day; null if
    ///     the funds cover every upkeep on the way. Only upkeep changes the funds while days pass, and each counts what the
    ///     base has installed by its day, so this is exact.
    /// </summary>
    public UpkeepForecast? BankruptingUpkeep(int days, UpkeepRates upkeep)
    {
        var target = Date.AddDays(days);
        var funds = Funds;
        for (var due = Date.StartOfNextMonth(); due.Day <= target.Day; due = due.StartOfNextMonth())
        {
            var forecast = UpkeepDueOn(due, upkeep, funds);
            if (forecast.WouldBankrupt)
                return forecast;
            funds = forecast.FundsAfter;
        }

        return null;
    }

    /// <summary>
    ///     The events ahead, in the order <see cref="Advance" /> resolves them: each job's and each installation's
    ///     completion, the next upkeep at <paramref name="upkeep" /> rates (<see cref="NextUpkeep" />) and, once the
    ///     market's stock has been drawn, its next restock. The upkeep is always there, so the list is never empty.
    /// </summary>
    public IReadOnlyList<TimelineEvent> Upcoming(UpkeepRates upkeep)
    {
        var upkeepDue = new UpkeepDue(NextUpkeep(upkeep));
        var restock = Market.NextRestock(Date) is { } day ? new TimelineEvent[] { new MarketRestock(day) } : [];
        return Timeline.Jobs.Select(job => (TimelineEvent)new JobCompletion(job))
            .Concat(Base.Upcoming)
            .Append(upkeepDue)
            .Concat(restock)
            .OrderBy(e => e.Date.Day)
            .ToList();
    }

    /// <summary>The upkeep at <paramref name="upkeep" /> rates that falls due at the next month rollover, counting what the base has installed by then.</summary>
    public UpkeepForecast NextUpkeep(UpkeepRates upkeep) => UpkeepDueOn(Date.StartOfNextMonth(), upkeep, Funds);

    private UpkeepForecast UpkeepDueOn(CalendarDate due, UpkeepRates upkeep, int funds)
    {
        var (amount, breakdown) = upkeep.Monthly(_units, Base.UpkeepOn(due), Pilots.Pilots);
        return new UpkeepForecast(due, amount, breakdown, funds - amount);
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
