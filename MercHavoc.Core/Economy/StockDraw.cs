using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Economy;

/// <summary>An entry of the market's stock: a listing drawn into one of its lists, with the count left to buy.</summary>
/// <param name="List">The list it is in: <see cref="Offers" />, or the id of the faction whose stock it is.</param>
/// <param name="Key">The listing's key (<see cref="Listing.Key" />).</param>
/// <param name="Kind">What the listing is.</param>
/// <param name="Count">How many are left to buy.</param>
public sealed record StockEntry(string List, string Key, ListingKind Kind, int Count)
{
    /// <summary>The list of the general offers.</summary>
    public const string Offers = "offers";
}

/// <summary>
///     Draws the market's stock in a sector at a restock. The draw is seeded by the outfit's founding seed, the restock's
///     number and the sector, so a reloaded save draws the same stock and only days passing change it.
/// </summary>
public static class StockDraw
{
    // Weights are scaled to whole numbers for the draw.
    private const double WeightScale = 1000;

    /// <summary>
    ///     The general offers of restock <paramref name="number" />: for each kind, its slots in <paramref name="rules" />
    ///     drawn from its pool in <paramref name="pools" />, each listing weighed by its grade's weight at the contract
    ///     <paramref name="ceiling" /> times its rarity and its <paramref name="lean" /> in the sector
    ///     <paramref name="sector" /> (1 without), and a piece of a chassis <paramref name="held" /> has plain pieces of by the
    ///     held-piece factor.
    /// </summary>
    public static IReadOnlyList<StockEntry> Offers(IReadOnlyDictionary<ListingKind, IReadOnlyList<Listing>> pools, StockRules rules, int ceiling,
        ChassisPieceStock held, long seed, int number, string sector = "", Func<Listing, double>? lean = null)
    {
        var random = Random(seed, number, StockEntry.Offers, sector);
        var grades = rules.GradeWeightsAt(ceiling);
        return Enum.GetValues(typeof(ListingKind)).Cast<ListingKind>()
            .SelectMany(kind => Draw(pools.TryGetValue(kind, out var pool) ? pool : [], rules.SlotsOf(kind), Weight,
                listing => rules.Quantity(listing.Kind, listing.Grade), random, StockEntry.Offers))
            .ToList();

        double Weight(Listing listing) =>
            grades[listing.Grade - 1] * listing.Rarity * (lean?.Invoke(listing) ?? 1) *
            (listing.Kind == ListingKind.Piece && held.Count(new ChassisPiece(ListingKeys.Piece(listing.Key)!)) > 0 ? rules.HeldPieceFactor : 1);
    }

    /// <summary>
    ///     Draws <paramref name="slots" /> different listings of <paramref name="pool" /> into the list <paramref name="list" />,
    ///     each with a probability in proportion to its <paramref name="weight" /> and a count drawn from its
    ///     <paramref name="quantity" />; fewer if fewer have a weight above 0. A listing of weight 0 is never drawn.
    /// </summary>
    public static IReadOnlyList<StockEntry> Draw(IReadOnlyList<Listing> pool, int slots, Func<Listing, double> weight, Func<Listing, QuantityRange> quantity,
        SeededRandom random, string list)
    {
        var candidates = pool
            .Select(listing => (Listing: listing, Weight: (int)Math.Round(weight(listing) * WeightScale)))
            .Where(candidate => candidate.Weight > 0)
            .OrderBy(candidate => candidate.Listing.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var drawn = new List<StockEntry>();
        while (drawn.Count < slots && candidates.Count > 0)
        {
            var picked = random.PickWeighted(candidates, candidate => candidate.Weight);
            candidates.Remove(picked);
            var range = quantity(picked.Listing);
            drawn.Add(new StockEntry(list, picked.Listing.Key, picked.Listing.Kind, random.Range(range.Min, range.Max)));
        }

        return drawn;
    }

    /// <summary>
    ///     The random sequence of the list <paramref name="list" /> at restock <paramref name="number" /> of an outfit founded
    ///     with <paramref name="seed" />, in the sector <paramref name="sector" /> or for a list that is the same everywhere.
    /// </summary>
    public static SeededRandom Random(long seed, int number, string list, string sector = "") =>
        SeededRandom.From(FormattableString.Invariant($"market {seed} {number} {list}{(sector == "" ? "" : "/")}{sector}"));
}
