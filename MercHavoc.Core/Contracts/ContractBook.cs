using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Contracts;

/// <summary>A settled contract, as the outfit remembers it.</summary>
/// <param name="ContractId">The contract's id.</param>
/// <param name="Name">The contract's name.</param>
/// <param name="EmployerId">The employer's content id.</param>
/// <param name="EmployerName">The employer's name.</param>
/// <param name="Ending">How its mission ended.</param>
/// <param name="Pay">Scrip earned, bonuses included; 0 on failure.</param>
/// <param name="StandingChange">The change in standing with the employer.</param>
/// <param name="Days">Days the contract takes on the outfit's calendar.</param>
/// <param name="Date">The day its mission ended.</param>
/// <param name="Bonus">The part of <paramref name="Pay" /> earned by bonus objectives.</param>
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
    int Bonus = 0)
{
    /// <summary>True if the contract was completed.</summary>
    public bool Success => Ending == ContractEnding.Completed;
}

/// <summary>
///     An outfit's contracts: the board of offered contracts, the accepted one, standing per employer and the settled
///     ones. A board is posted from a seed; settling a contract clears the board and moves to the next seed, so the next
///     board is new.
/// </summary>
public sealed class ContractBook
{
    private readonly List<Contract> _board;
    private readonly Dictionary<string, int> _standing;
    private readonly List<ContractRecord> _history;

    /// <summary>Restores a book from its parts.</summary>
    public ContractBook(long seed, IEnumerable<Contract> board, Contract? accepted, IReadOnlyDictionary<string, int> standing, IEnumerable<ContractRecord> history)
    {
        Seed = seed;
        _board = board.ToList();
        Accepted = accepted;
        _standing = standing.ToDictionary(pair => pair.Key, pair => pair.Value);
        _history = history.ToList();
    }

    /// <summary>The seed of the current or next board.</summary>
    public long Seed { get; private set; }

    /// <summary>The contracts on offer.</summary>
    public IReadOnlyList<Contract> Board => _board;

    /// <summary>The accepted contract, or null.</summary>
    public Contract? Accepted { get; private set; }

    /// <summary>Standing per employer id; an employer not listed has 0.</summary>
    public IReadOnlyDictionary<string, int> Standing => _standing;

    /// <summary>Settled contracts, oldest first.</summary>
    public IReadOnlyList<ContractRecord> History => _history;

    /// <summary>An empty book whose first board comes from <paramref name="seed" />.</summary>
    public static ContractBook New(long seed) => new(seed, [], null, new Dictionary<string, int>(), []);

    /// <summary>The outfit's standing with <paramref name="employerId" />.</summary>
    public int StandingWith(string employerId) => _standing.TryGetValue(employerId, out var standing) ? standing : 0;

    /// <summary>Posts a board of <paramref name="size" /> contracts if the board is empty and none is accepted; returns true if it did.</summary>
    public bool PostBoard(ContractGenerator generator, int size)
    {
        if (_board.Count > 0 || Accepted != null)
            return false;

        _board.AddRange(generator.Generate(Seed, size));
        return true;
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
        return contract;
    }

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

    /// <summary>Puts <paramref name="contract" /> on the board in place of the contract <paramref name="id" />, for testing; returns it.</summary>
    /// <exception cref="InvalidOperationException">There is no such contract on the board, or the new one's id is on it.</exception>
    public Contract Replace(string id, Contract contract)
    {
        var index = _board.FindIndex(c => c.Id == id);
        if (index < 0)
            throw new InvalidOperationException($"There is no contract '{id}' on the board");
        if (contract.Id != id && _board.Any(c => c.Id == contract.Id))
            throw new InvalidOperationException($"Contract '{contract.Id}' is already on the board");
        _board[index] = contract;
        return contract;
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

    /// <summary>Puts the accepted contract back on the board, as if it hadn't been accepted.</summary>
    public void CancelAcceptance()
    {
        if (Accepted == null)
            return;
        _board.Insert(0, Accepted);
        Accepted = null;
    }

    /// <summary>
    ///     Settles the accepted contract by its mission's <paramref name="report" />: on completion it earns its pay and
    ///     bonuses and standing with the employer rises; otherwise it earns nothing and standing falls. The board is
    ///     cleared for the next seed. The company's side follows with <see cref="ApplyLastTo" />.
    /// </summary>
    /// <param name="report">How the mission went.</param>
    /// <param name="today">The day the mission ended.</param>
    /// <exception cref="InvalidOperationException">No contract is accepted.</exception>
    public ContractRecord Settle(MissionReport report, CalendarDate today)
    {
        var record = Preview(report, today);
        _standing[record.EmployerId] = StandingWith(record.EmployerId) + record.StandingChange;
        _history.Add(record);
        Accepted = null;
        _board.Clear();
        Seed = unchecked((long)new SeededRandom(Seed).NextULong());
        return record;
    }

    /// <summary>
    ///     The record <see cref="Settle" /> would book for the accepted contract by <paramref name="report" />: its pay,
    ///     the bonus part of it and the change in standing. The book doesn't change.
    /// </summary>
    /// <exception cref="InvalidOperationException">No contract is accepted.</exception>
    public ContractRecord Preview(MissionReport report, CalendarDate today)
    {
        var contract = Accepted ?? throw new InvalidOperationException("No contract is accepted");

        var success = report.Ending == ContractEnding.Completed;
        var bonuses = Math.Min(report.BonusObjectivesCompleted, contract.Objectives.Count(o => !o.Required));
        var bonus = success ? contract.BonusPerObjective * bonuses : 0;
        var pay = success ? contract.Pay + bonus : 0;
        var standingChange = success ? contract.StandingGain : -contract.StandingLoss;
        return new ContractRecord(contract.Id, contract.Name, contract.EmployerId, contract.EmployerName, report.Ending, pay,
            standingChange, contract.Days, today, bonus);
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
        return company.Advance(record.Days, upkeep);
    }
}
