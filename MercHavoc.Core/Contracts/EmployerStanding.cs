using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>The outfit's standing with one employer.</summary>
/// <param name="EmployerId">The employer's content id.</param>
/// <param name="Name">The employer's name, or its id when the book names it nowhere.</param>
/// <param name="Standing">The standing.</param>
public sealed record EmployerStanding(string EmployerId, string Name, int Standing)
{
    /// <summary>
    ///     The standing with every employer the book has standing with, by name. Names come from the board, the accepted
    ///     contract and the settled contracts, in that order of preference.
    /// </summary>
    public static IReadOnlyList<EmployerStanding> Of(ContractBook book)
    {
        var names = new Dictionary<string, string>();
        foreach (var record in book.History)
            names[record.EmployerId] = record.EmployerName;
        if (book.Accepted != null)
            names[book.Accepted.EmployerId] = book.Accepted.EmployerName;
        foreach (var contract in book.Board)
            names[contract.EmployerId] = contract.EmployerName;

        return book.Standing
            .Select(pair => new EmployerStanding(pair.Key, names.TryGetValue(pair.Key, out var name) ? name : pair.Key, pair.Value))
            .OrderBy(standing => standing.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
