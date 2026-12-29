using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Pilots;

/// <summary>Why a candidate can't be hired.</summary>
public enum HireRefusal
{
    /// <summary>They can.</summary>
    None,

    /// <summary>The funds don't cover the fee.</summary>
    InsufficientFunds
}

/// <summary>The outcome of <see cref="Company.Hire" />.</summary>
/// <param name="Candidate">The candidate.</param>
/// <param name="Fee">Their fee in Scrip.</param>
/// <param name="Refusal">Why they weren't hired.</param>
/// <param name="Pilot">The pilot they became, or null if refused.</param>
public sealed record HireOutcome(PilotProfile Candidate, int Fee, HireRefusal Refusal, Pilot? Pilot);

/// <summary>
///     The candidates for hire as the outfit last saw them: those drawn at a market restock who haven't been hired. A new
///     outfit's list has never been drawn.
/// </summary>
public sealed class HiringList
{
    /// <summary>The name of the random sequence pilots are drawn from (<see cref="StockDraw.Random" />).</summary>
    internal const string Sequence = "pilots";

    private readonly List<PilotProfile> _candidates;

    /// <summary>Restores the list drawn at restock <paramref name="restockNumber" />; 0 means it has never been drawn.</summary>
    public HiringList(int restockNumber = 0, IEnumerable<PilotProfile>? candidates = null)
    {
        RestockNumber = restockNumber;
        _candidates = (candidates ?? []).ToList();
    }

    /// <summary>The number of the market restock it was drawn at, or 0 if it has never been drawn.</summary>
    public int RestockNumber { get; private set; }

    /// <summary>The candidates, in the order they were drawn.</summary>
    public IReadOnlyList<PilotProfile> Candidates => _candidates;

    /// <summary>
    ///     Draws the candidates of <paramref name="company" /> anew from <paramref name="book" /> if the market has had a
    ///     restock since they were last drawn: the rules' number and what the base adds, with points weighed at the contract
    ///     <paramref name="ceiling" />. The draw is seeded by the outfit's founding seed and the restock's number. Nothing
    ///     changes for an outfit that has ended or whose market has never been drawn.
    /// </summary>
    /// <returns>True if they were drawn.</returns>
    public static bool Restock(Company company, PilotBook book, int ceiling)
    {
        var list = company.Pilots.Hiring;
        var number = company.Market.RestockNumber;
        if (company.HasEnded || number == list.RestockNumber)
            return false;

        var candidates = new List<PilotProfile>();
        var random = StockDraw.Random(company.FoundingSeed, number, Sequence);
        var count = book.Rules.Hire.Candidates + company.Base.AddedCandidates;
        while (candidates.Count < count)
            candidates.Add(book.DrawCandidate(random, ceiling, company.Pilots.FamilyNames(candidates)));

        list._candidates.Clear();
        list._candidates.AddRange(candidates);
        list.RestockNumber = number;
        return true;
    }

    /// <summary>Takes the candidate at <paramref name="index" /> off the list.</summary>
    internal void Take(int index) => _candidates.RemoveAt(index);
}
