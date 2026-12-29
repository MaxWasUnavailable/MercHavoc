using System.Collections.Generic;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Reputations;

namespace MercHavoc.Core.Economy;

/// <summary>
///     The stock of a faction with a <see cref="FactionMarket" />, drawn into the list named by its id: its catalogue
///     variants on the market, the item variants they carry and its offers. Its exclusive builds are sold only there. It is
///     sold in the sectors the faction holds.
/// </summary>
/// <param name="Faction">The faction.</param>
/// <param name="Pool">The listings its entries are drawn from.</param>
/// <param name="Exclusive">The keys of its catalogue variants of its exclusive tiers, left out of the general pools.</param>
/// <param name="Gear">The keys of what it fields and carries: its pool and the other items its variants carry.</param>
public sealed record FactionStock(Faction Faction, IReadOnlyList<Listing> Pool, IReadOnlyCollection<string> Exclusive, IReadOnlyCollection<string> Gear)
{
    /// <summary>The stock list its entries are in: the faction's id.</summary>
    public string List => Faction.Id;
}

/// <summary>A purchase from the stock of the faction <paramref name="FactionId" />, gated by the outfit's <paramref name="Reputation" /> with it.</summary>
/// <param name="FactionId">The faction whose stock is bought from.</param>
/// <param name="Reputation">The outfit's reputation.</param>
public sealed record FactionAccess(string FactionId, Reputation Reputation);
