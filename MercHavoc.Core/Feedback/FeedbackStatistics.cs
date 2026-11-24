using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Feedback;

/// <summary>How many contracts an outfit settled, and how.</summary>
internal sealed record ContractCount(int Settled, int Completed, int Failed, int Abandoned)
{
    public static ContractCount Of(ContractBook book)
    {
        var completed = book.History.Count(record => record.Success);
        var abandoned = book.History.Count(record => record.Ending == ContractEnding.Withdrawn);
        return new ContractCount(book.History.Count, completed, book.History.Count - completed - abandoned, abandoned);
    }
}

/// <summary>What became of the units an outfit has had: each one no longer owned was sold or lost.</summary>
internal sealed record UnitCount(int Owned, int Lost, int Sold)
{
    public static UnitCount Of(Company company)
    {
        var sold = company.Ledger.Entries.Count(Market.IsUnitSale);
        return new UnitCount(company.Units.Count, company.NextUnitId - 1 - company.Units.Count - sold, sold);
    }
}

/// <summary>An outfit's ledger entries of one kind.</summary>
internal sealed record LedgerTotals(LedgerEntryKind Kind, int Count, int Amount)
{
    public static IEnumerable<LedgerTotals> Of(Ledger ledger) =>
        ledger.Entries.GroupBy(entry => entry.Kind).OrderBy(group => group.Key)
            .Select(group => new LedgerTotals(group.Key, group.Count(), group.Sum(entry => entry.Amount)));
}
