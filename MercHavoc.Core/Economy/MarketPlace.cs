using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Worlds;

namespace MercHavoc.Core.Economy;

/// <summary>What the market of a sector has more or less of, whoever holds it.</summary>
/// <param name="Slots">The offers drawn per restock of the kinds that have their own number there.</param>
/// <param name="Weights">
///     Factors on the draw weights of listings, by key or by the game's name of an item type. One of a chassis counts for
///     its variants and pieces, one of a base item for its item variants. The closest one counts: a listing's own, then
///     its chassis's or base item's, then its type's.
/// </param>
public sealed record SectorMarket(IReadOnlyDictionary<ListingKind, int> Slots, IReadOnlyDictionary<string, double> Weights)
{
    /// <summary>A market like any other.</summary>
    public static SectorMarket Plain { get; } = new(new Dictionary<ListingKind, int>(), new Dictionary<string, double>());

    /// <summary>The factor on the draw weight of <paramref name="listing" />.</summary>
    public double WeightOf(Listing listing) =>
        new[] { listing.Key, listing.Source, listing.Type }
            .Select(key => key != null && Weights.TryGetValue(key, out var weight) ? weight : (double?)null)
            .FirstOrDefault(weight => weight != null) ?? 1;
}

/// <summary>How a sector's holder and an attack on it change its market.</summary>
/// <param name="HolderWeight">The factor on the draw weight of the holder's gear (<see cref="FactionStock.Gear" />) among the offers.</param>
/// <param name="HolderDiscount">The share of the price taken off the holder's gear among the offers.</param>
/// <param name="ContestedWeapons">The factor on what weapons cost and sell for in a contested sector.</param>
/// <param name="ContestedRepairs">The factor on what repairs cost in a contested sector.</param>
public sealed record SectorMarketRules(double HolderWeight, double HolderDiscount, double ContestedWeapons, double ContestedRepairs)
{
    /// <summary>Rules by which every sector's market is alike.</summary>
    public static SectorMarketRules None { get; } = new(1, 0, 1, 1);

    /// <summary>The factor on what repairs cost at <paramref name="place" />.</summary>
    public double RepairsAt(MarketPlace place) => place.Contested ? ContestedRepairs : 1;
}

/// <summary>Where a <see cref="Market" /> is: the sector whose stock it sells, who holds it and whether it is contested.</summary>
/// <param name="Sector">The sector's id.</param>
/// <param name="Holder">Who holds it, or null for no one.</param>
/// <param name="Contested">True while it is attacked.</param>
/// <param name="Market">What it has more or less of.</param>
public sealed record MarketPlace(string Sector, Holder? Holder, bool Contested, SectorMarket Market)
{
    /// <summary>In no sector.</summary>
    public static MarketPlace Nowhere { get; } = new("", null, false, SectorMarket.Plain);

    /// <summary>The market of a sector in the state <paramref name="state" />.</summary>
    public static MarketPlace In(SectorState state) => new(state.Sector.Id, state.Holder, state.Contest != null, state.Sector.Market);

    /// <summary>True when the faction <paramref name="factionId" /> belongs to its holder.</summary>
    public bool IsHeldBy(string factionId) => Holder?.Includes(factionId) == true;
}
