using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Reputations;

/// <summary>The outfit's standing with one faction.</summary>
/// <param name="FactionId">The faction's content id.</param>
/// <param name="Name">The faction's name, or its id when the content has no such faction.</param>
/// <param name="Standing">The standing.</param>
public sealed record FactionStanding(string FactionId, string Name, int Standing)
{
    /// <summary>The standing with every faction <paramref name="reputation" /> lists one with, by name.</summary>
    public static IReadOnlyList<FactionStanding> Of(Reputation reputation) =>
        reputation.Standings
            .Select(pair => new FactionStanding(pair.Key, reputation.Rules.Faction(pair.Key)?.Name ?? pair.Key, pair.Value))
            .OrderBy(standing => standing.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
}
