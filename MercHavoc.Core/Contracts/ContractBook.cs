using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Worlds;

namespace MercHavoc.Core.Contracts;

/// <summary>A settled contract, as the outfit remembers it.</summary>
/// <param name="ContractId">The contract's id.</param>
/// <param name="Name">The contract's name.</param>
/// <param name="EmployerId">The employer's content id.</param>
/// <param name="EmployerName">The employer's name.</param>
/// <param name="Ending">How its mission ended.</param>
/// <param name="Pay">Scrip earned, bonuses included; 0 on failure.</param>
/// <param name="StandingChange">The change in standing with the employer, within its cap.</param>
/// <param name="Days">Days the contract takes on the outfit's calendar.</param>
/// <param name="Date">The day its mission ended.</param>
/// <param name="Bonus">The part of <paramref name="Pay" /> earned by bonus objectives, the pieces beyond a share among them.</param>
/// <param name="NotorietyChange">The change in notoriety, within its range.</param>
/// <param name="Opposition">The change in standing with the target faction, within its cap, or null for none.</param>
/// <param name="Front">What it did to the front of its sector, or null for nothing.</param>
public sealed record ContractRecord(
    string ContractId,
    string Name,
    string EmployerId,
    string EmployerName,
    ContractEnding Ending,
    int Pay,
    int StandingChange,
    int Days,
    CalendarDate Date,
    int Bonus = 0,
    int NotorietyChange = 0,
    OppositionChange? Opposition = null,
    FrontMove? Front = null)
{
    /// <summary>True if the contract was completed.</summary>
    public bool Success => Ending == ContractEnding.Completed;

    /// <summary>True if it was given up before its mission was launched (<see cref="ContractBook.GiveUp" />), so there is nothing to debrief.</summary>
    public bool GivenUp => Ending == ContractEnding.Withdrawn && Days == 0;
}

/// <summary>How the mission of a contract ended: what the contract settles with.</summary>
/// <param name="ContractId">The contract's id.</param>
/// <param name="Report">How the mission ended and what was done in it.</param>
/// <param name="Outcome">What happened to the outfit's units and the enemy.</param>
public sealed record Conclusion(string ContractId, MissionReport Report, MissionOutcome Outcome);

/// <summary>
///     An outfit's contracts: the board of offered contracts, the accepted one, the outfit's reputation and the settled
///     contracts. A board is posted from a seed, the reputation and where the outfit stands. Settling a contract clears it
///     and moves to the next seed, so the next board is new; a board that is too old while none is accepted goes the same
///     way (<see cref="Expire" />).
/// </summary>
public sealed class ContractBook
{
    private readonly List<Contract> _board;
    private readonly List<ContractRecord> _history;
    private readonly List<string> _promised;

    /// <summary>Restores a book from its parts; without the day its board was <paramref name="posted" />, that is the founding day.</summary>
    public ContractBook(long seed, IEnumerable<Contract> board, Contract? accepted, Reputation reputation, IEnumerable<ContractRecord> history,
        Conclusion? concluded = null, CalendarDate? posted = null, bool launched = false, string? lastEncounter = null, IEnumerable<string>? promised = null)
    {
        Concluded = concluded;
        LastEncounter = lastEncounter;
        _promised = (promised ?? []).ToList();
        Seed = seed;
        Launched = launched && accepted != null;
        Posted = posted ?? CalendarDate.First;
        _board = board.ToList();
        Accepted = accepted;
        Reputation = reputation;
        _history = history.ToList();
    }

    /// <summary>The seed of the current or next board.</summary>
    public long Seed { get; private set; }

    /// <summary>The contracts on offer.</summary>
    public IReadOnlyList<Contract> Board => _board;

    /// <summary>The day the latest board was posted.</summary>
    public CalendarDate Posted { get; private set; }

    /// <summary>The accepted contract, or null.</summary>
    public Contract? Accepted { get; private set; }

    /// <summary>
    ///     True once the accepted contract's mission was launched. Without a running mission it settles then
    ///     (<see cref="SettleConcluded" />); before that it waits for the outfit.
    /// </summary>
    public bool Launched { get; private set; }

    /// <summary>
    ///     How the mission of the accepted contract ended, or of the one settled last, whose debrief may still have to be
    ///     resolved from it; null while a mission is open and after one that left nothing known.
    /// </summary>
    public Conclusion? Concluded { get; private set; }

    /// <summary>The units on each side of the largest duel on offer with more than <paramref name="squadLimit" /> of them, or 0 without one.</summary>
    public int LargestDuelOver(int squadLimit) => _board.Select(contract => contract.DuelSize).Where(size => size > squadLimit).DefaultIfEmpty(0).Max();

    /// <summary>The outfit's reputation, which settling contracts changes.</summary>
    public Reputation Reputation { get; }

    /// <summary>Settled contracts, oldest first.</summary>
    public IReadOnlyList<ContractRecord> History => _history;

    /// <summary>An empty book of a new outfit whose first board comes from <paramref name="seed" />.</summary>
    public static ContractBook New(long seed, ReputationRules rules) => new(seed, [], null, Reputation.New(rules), []);

    /// <summary>
    ///     Posts a board of <paramref name="rules" /> on <paramref name="today" />, with the <paramref name="days" /> from the
    ///     outfit to a template and who has the sector it lies in (<paramref name="sectors" />), if the board is empty and no
    ///     contract is accepted; returns true if it did.
    /// </summary>
    public bool PostBoard(ContractGenerator generator, BoardRules rules, CalendarDate today, Func<ContractTemplate, int> days,
        Func<ContractTemplate, SectorState>? sectors = null)
    {
        if (_board.Count > 0 || Accepted != null)
            return false;

        _board.AddRange(generator.GenerateBoard(Seed, rules, Reputation, days, sectors));
        Posted = today;
        return true;
    }

    /// <summary>
    ///     Clears a board that is <paramref name="renewDays" /> old on <paramref name="today" /> for a new one, unless a
    ///     contract is accepted; returns true if it did.
    /// </summary>
    public bool Expire(CalendarDate today, int renewDays)
    {
        if (_board.Count == 0 || Accepted != null || today.Day - Posted.Day < renewDays)
            return false;

        ClearBoard();
        return true;
    }

    /// <summary>Takes the offers <paramref name="gone" /> holds for off the board, not the accepted contract; returns true if there were any.</summary>
    public bool Drop(Predicate<Contract> gone) => _board.RemoveAll(gone) > 0;

    /// <summary>Clears the board and moves to the next seed, so the next board is new.</summary>
    /// <exception cref="InvalidOperationException">A contract is accepted.</exception>
    public void ClearBoard()
    {
        if (Accepted != null)
            throw new InvalidOperationException($"Contract '{Accepted.Name}' is accepted");
        _board.Clear();
        Seed = unchecked((long)new SeededRandom(Seed).NextULong());
    }

    /// <summary>
    ///     Gives the board's and the accepted contract a briefing from <paramref name="write" /> where they have none and it
    ///     writes one; returns true if any changed.
    /// </summary>
    public bool Brief(Func<Contract, string?> write)
    {
        var changed = false;
        for (var i = 0; i < _board.Count; i++)
        {
            if (Briefed(_board[i], write) is { } briefed)
            {
                _board[i] = briefed;
                changed = true;
            }
        }

        if (Accepted != null && Briefed(Accepted, write) is { } accepted)
        {
            Accepted = accepted;
            changed = true;
        }

        return changed;
    }

    private static Contract? Briefed(Contract contract, Func<Contract, string?> write) =>
        contract.Briefing == null && write(contract) is { } briefing ? contract with { Briefing = briefing } : null;

    /// <summary>Accepts the board's contract <paramref name="id" />.</summary>
    /// <exception cref="InvalidOperationException">A contract is already accepted, or there is no such contract.</exception>
    public Contract Accept(string id)
    {
        if (Accepted != null)
            throw new InvalidOperationException($"Contract '{Accepted.Name}' is already accepted");
        var contract = _board.FirstOrDefault(c => c.Id == id) ?? throw new InvalidOperationException($"There is no contract '{id}' on the board");

        _board.Remove(contract);
        Accepted = contract;
        Concluded = null;
        return contract;
    }

    /// <summary>Keeps how the accepted contract's mission ended, for the contract to settle with.</summary>
    /// <exception cref="InvalidOperationException">No contract is accepted.</exception>
    public void Conclude(MissionReport report, MissionOutcome outcome) =>
        Concluded = new Conclusion((Accepted ?? throw new InvalidOperationException("No contract is accepted")).Id, report, outcome);

    /// <summary>
    ///     Settles the accepted contract (<see cref="Settle(MissionReport, CalendarDate, FrontMove)" />) by how its mission
    ///     ended (<see cref="Conclude" />), or as abandoned if the mission is gone without that, as when the game was closed
    ///     during it.
    /// </summary>
    /// <param name="today">The day the mission ended.</param>
    /// <param name="front">What the contract does to the front of its sector by whether it was completed, or null for nothing.</param>
    /// <exception cref="InvalidOperationException">No contract is accepted.</exception>
    public ContractRecord SettleConcluded(CalendarDate today, Func<Contract, bool, FrontMove?>? front = null)
    {
        var contract = Accepted ?? throw new InvalidOperationException("No contract is accepted");
        var report = Concluded?.Report ?? new MissionReport(ContractEnding.Withdrawn, 0);
        return Settle(report, today, front?.Invoke(contract, report.Ending == ContractEnding.Completed));
    }

    /// <summary>What happened in the mission of the contract <paramref name="record" /> settled last, or that nothing is known of it.</summary>
    public MissionOutcome OutcomeOf(ContractRecord record) => Concluded is { } concluded && concluded.ContractId == record.ContractId ? concluded.Outcome : MissionOutcome.Unknown;

    /// <summary>Gives the board's contract <paramref name="id" /> <paramref name="force" /> (null for none), for testing; returns it.</summary>
    /// <exception cref="InvalidOperationException">There is no such contract on the board.</exception>
    public Contract AttachForce(string id, ContractForce? force)
    {
        var index = _board.FindIndex(c => c.Id == id);
        if (index < 0)
            throw new InvalidOperationException($"There is no contract '{id}' on the board");
        _board[index] = _board[index] with { Force = force };
        return _board[index];
    }

    /// <summary>Posts <paramref name="contract" /> in place of the contract <paramref name="id" />, for testing; returns it.</summary>
    /// <exception cref="InvalidOperationException">There is no such contract on the board, or the new one's id is on it.</exception>
    public Contract Replace(string id, Contract contract)
    {
        var index = _board.FindIndex(c => c.Id == id);
        if (index < 0)
            throw new InvalidOperationException($"There is no contract '{id}' on the board");
        if (contract.Id != id && _board.Any(c => c.Id == contract.Id))
            throw new InvalidOperationException($"Contract '{contract.Id}' is already on the board");
        return _board[index] = contract;
    }

    /// <summary>Gives the board's contract <paramref name="id" /> <paramref name="objectives" />, for testing; returns it.</summary>
    /// <exception cref="InvalidOperationException">There is no such contract on the board, or none of the objectives is required.</exception>
    public Contract ChangeObjectives(string id, IReadOnlyList<ContractObjective> objectives)
    {
        var index = _board.FindIndex(c => c.Id == id);
        if (index < 0)
            throw new InvalidOperationException($"There is no contract '{id}' on the board");
        if (!objectives.Any(o => o.Required))
            throw new InvalidOperationException("A contract needs a required objective");
        _board[index] = _board[index] with { Objectives = objectives };
        return _board[index];
    }

    /// <summary>Marks the accepted contract as <see cref="Launched" />; to be saved before its mission loads.</summary>
    /// <exception cref="InvalidOperationException">No contract is accepted, or its mission was launched before.</exception>
    public void Launch()
    {
        if (Accepted == null)
            throw new InvalidOperationException("No contract is accepted");
        if (Launched)
            throw new InvalidOperationException($"The mission of contract '{Accepted.Name}' was launched before");
        Launched = true;
    }

    /// <summary>Takes <see cref="Launch" /> back for a mission that couldn't load.</summary>
    public void CancelLaunch() => Launched = false;

    /// <summary>
    ///     Settles the accepted contract by its mission's <paramref name="report" />: on completion it earns its pay and
    ///     bonuses; otherwise it earns nothing. The reputation changes by its stakes, and the board is cleared for the
    ///     next seed. The war's side follows with <see cref="CountIn" /> and the company's with <see cref="ApplyLastTo" />.
    /// </summary>
    /// <param name="report">How the mission went.</param>
    /// <param name="today">The day the mission ended.</param>
    /// <param name="front">What the contract did to the front of its sector (<see cref="War.MoveOf" />), or null for nothing.</param>
    /// <exception cref="InvalidOperationException">No contract is accepted.</exception>
    public ContractRecord Settle(MissionReport report, CalendarDate today, FrontMove? front = null) =>
        Settle(Preview(report, today) with { Front = front });

    /// <summary>
    ///     Settles the accepted contract as abandoned before its mission was launched (<see cref="Forfeit" />), as
    ///     <see cref="Settle(MissionReport, CalendarDate, FrontMove)" /> does.
    /// </summary>
    /// <param name="today">The day it is given up.</param>
    /// <param name="front">What that did to the front of its sector, or null for nothing.</param>
    /// <exception cref="InvalidOperationException">No contract is accepted, or its mission was launched.</exception>
    public ContractRecord GiveUp(CalendarDate today, FrontMove? front = null) => Settle(Forfeit(today) with { Front = front });

    /// <summary>The record <see cref="GiveUp" /> would book: a failed contract without its work days. The book doesn't change.</summary>
    /// <exception cref="InvalidOperationException">No contract is accepted, or its mission was launched.</exception>
    public ContractRecord Forfeit(CalendarDate today) => Launched
        ? throw new InvalidOperationException($"The mission of contract '{Accepted!.Name}' was launched")
        : Preview(new MissionReport(ContractEnding.Withdrawn, 0), today) with { Days = 0 };

    private ContractRecord Settle(ContractRecord record)
    {
        Reputation.Settle(Accepted!, record.Success);
        _history.Add(record);
        Accepted = null;
        Launched = false;
        ClearBoard();
        return record;
    }

    /// <summary>
    ///     The record <see cref="Settle(MissionReport, CalendarDate, FrontMove)" /> would book for the accepted contract by <paramref name="report" />: its pay,
    ///     the bonus part of it and the changes in reputation. The book doesn't change.
    /// </summary>
    /// <exception cref="InvalidOperationException">No contract is accepted.</exception>
    public ContractRecord Preview(MissionReport report, CalendarDate today)
    {
        var contract = Accepted ?? throw new InvalidOperationException("No contract is accepted");

        var success = report.Ending == ContractEnding.Completed;
        var bonuses = Math.Min(report.BonusObjectivesCompleted, contract.Bonuses.Count());
        var pieces = Math.Min(report.RestPieces, contract.Rest?.Spec!.Rest!.Pieces ?? 0);
        var bonus = success ? contract.BonusPerObjective * bonuses + contract.PayPerPiece * pieces : 0;
        var pay = success ? contract.Pay + bonus : 0;
        var change = Reputation.Preview(contract, success);
        return new ContractRecord(contract.Id, contract.Name, contract.EmployerId, contract.EmployerName, report.Ending, pay,
            change.Standing, contract.Days, today, bonus, change.Notoriety, change.Opposition);
    }

    /// <summary>
    ///     Counts the settled contracts in <paramref name="war" /> that came after the last one it has counted, and likewise
    ///     what <paramref name="encounters" /> did to fronts, each on its day: all of them in a war that has counted none.
    ///     Returns what happened, oldest first. An encounter comes before a contract that ended the same day, since none ends
    ///     while an encounter waits.
    /// </summary>
    public IReadOnlyList<WarEvent> CountIn(War war, IReadOnlyList<EncounterFront>? encounters = null)
    {
        var fronts = (encounters ?? []).ToList();
        var contracts = _history.Skip(_history.FindLastIndex(r => r.ContractId == war.LastContract) + 1)
            .Select(record => (record.Date.Day, Count: (Func<IReadOnlyList<WarEvent>>)(() => war.Push(record.Date, record.Front, record.ContractId))));
        return fronts.Skip(fronts.FindLastIndex(front => front.Key == war.LastEncounter) + 1)
            .Select(front => (front.Day.Day, Count: (Func<IReadOnlyList<WarEvent>>)(() => war.PushEncounter(front))))
            .Concat(contracts).OrderBy(deed => deed.Day).SelectMany(deed => deed.Count()).ToList();
    }

    /// <summary>The key of the last encounter whose changes the book has (<see cref="Apply" />), or null for none.</summary>
    public string? LastEncounter { get; private set; }

    /// <summary>The offers encounters brought that aren't posted yet, each by its employer's id, or empty for anybody.</summary>
    public IReadOnlyList<string> Promised => _promised;

    /// <summary>
    ///     Applies what <paramref name="answered" /> changes here, unless it was before: standing, and offers, which
    ///     <see cref="PostPromised" /> posts. Returns true if it did.
    /// </summary>
    public bool Apply(AnsweredEncounter answered)
    {
        if (answered.Key == LastEncounter)
            return false;

        LastEncounter = answered.Key;
        foreach (var change in answered.Changes)
        {
            if (change.Kind == EncounterChangeKind.Standing)
                Reputation.ChangeStanding(change.Id!, change.Amount);
            else if (change.Kind == EncounterChangeKind.Offer)
                _promised.Add(change.Id ?? "");
        }

        return true;
    }

    /// <summary>
    ///     Posts the <see cref="Promised" /> offers in the first ring of <paramref name="rules" /> beside those on the board, if
    ///     there are any and no contract is accepted; returns true if it did. The rest is as for <see cref="PostBoard" />.
    /// </summary>
    public bool PostPromised(ContractGenerator generator, BoardRules rules, Func<ContractTemplate, int> days, Func<ContractTemplate, SectorState>? sectors = null)
    {
        if (_promised.Count == 0 || _board.Count == 0 || Accepted != null)
            return false;

        foreach (var employer in _promised)
            _board.Add(generator.GenerateOffer(Seed, _board, rules, Reputation, days, sectors, employer == "" ? null : employer));
        _promised.Clear();
        return true;
    }

    /// <summary>
    ///     Applies the latest settled contract to <paramref name="company" /> unless its ledger already has it: a
    ///     <see cref="LedgerEntryKind.Contract" /> entry with the pay (0 on failure) referencing the contract, then the
    ///     contract's days pass, charging <paramref name="upkeep" /> on month rollovers. Returns null if there was nothing
    ///     to apply, so a company saved before or after a settlement ends up with it exactly once.
    /// </summary>
    /// <exception cref="InvalidOperationException">The company has ended.</exception>
    public CalendarAdvance? ApplyLastTo(Company company, UpkeepRates upkeep)
    {
        var record = _history.LastOrDefault();
        if (record == null || company.Ledger.HasReference(record.ContractId))
            return null;
        if (company.HasEnded)
            throw new InvalidOperationException("The outfit has ended");

        company.Ledger.Record(company.Date, LedgerEntryKind.Contract, record.Pay,
            $"Contract '{record.Name}' for {record.EmployerName}: {EndingText.Outcome(record.Ending)}",
            record.ContractId);
        return record.Days > 0 ? company.Advance(record.Days, upkeep) : new CalendarAdvance(company.Date, company.Date, [], [], [], false);
    }
}
