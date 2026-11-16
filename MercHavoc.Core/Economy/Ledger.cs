using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Economy;

/// <summary>What a ledger entry is for.</summary>
public enum LedgerEntryKind
{
    /// <summary>The funds an outfit is founded with.</summary>
    Founding,

    /// <summary>Monthly running costs.</summary>
    Upkeep,

    /// <summary>Fitting and removing items on a unit.</summary>
    Refit
}

/// <summary>A dated change to an outfit's funds.</summary>
/// <param name="Date">When it happened.</param>
/// <param name="Kind">What it is for.</param>
/// <param name="Amount">Scrip received (positive) or paid (negative).</param>
/// <param name="Description">A line for the player.</param>
public sealed record LedgerEntry(CalendarDate Date, LedgerEntryKind Kind, int Amount, string Description);

/// <summary>An outfit's funds as the record of every change to them, oldest first. The balance can go negative.</summary>
public sealed class Ledger
{
    private readonly List<LedgerEntry> _entries;

    /// <summary>Creates a ledger holding <paramref name="entries" />, oldest first.</summary>
    public Ledger(IEnumerable<LedgerEntry> entries) => _entries = entries.ToList();

    /// <summary>All entries, oldest first.</summary>
    public IReadOnlyList<LedgerEntry> Entries => _entries;

    /// <summary>The funds in Scrip: the sum of all entries.</summary>
    public int Balance => _entries.Sum(entry => entry.Amount);

    /// <summary>Records a change to the funds and returns its entry.</summary>
    public LedgerEntry Record(CalendarDate date, LedgerEntryKind kind, int amount, string description)
    {
        var entry = new LedgerEntry(date, kind, amount, description);
        _entries.Add(entry);
        return entry;
    }

    /// <summary>The latest <paramref name="count" /> entries, newest first.</summary>
    public IReadOnlyList<LedgerEntry> Recent(int count) => _entries.AsEnumerable().Reverse().Take(count).ToList();
}
