using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Reputations;

/// <summary>The outfit's standing with one faction.</summary>
/// <param name="FactionId">The faction's content id.</param>
/// <param name="Name">The faction's name, or its id when the content has no such faction.</param>
/// <param name="Standing">The standing.</param>
/// <param name="Band">The word of its band.</param>
/// <param name="Tone">The tone of its band.</param>
public sealed record FactionStanding(string FactionId, string Name, int Standing, string Band, StatusTone Tone)
{
    /// <summary>The standing with every employer and every faction that keeps one as the opposing force, by name.</summary>
    public static IReadOnlyList<FactionStanding> Of(Reputation reputation) =>
        reputation.Rules.Factions
            .Where(faction => faction.IsEmployer || faction.Opposition != null)
            .Select(faction => With(reputation, faction.Id))
            .OrderBy(standing => standing.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>The standing with <paramref name="factionId" />.</summary>
    public static FactionStanding With(Reputation reputation, string factionId)
    {
        var standing = reputation.StandingWith(factionId);
        var rules = reputation.Rules.Standing;
        return new FactionStanding(factionId, reputation.Rules.Faction(factionId)?.Name ?? factionId, standing,
            rules.BandAt(standing).Name, rules.ToneAt(standing));
    }

    /// <summary>The standing with <paramref name="factionId" /> as the opposing force, or null when it keeps none as one.</summary>
    public static FactionStanding? Opposing(Reputation reputation, string factionId) =>
        reputation.Rules.Faction(factionId)?.Opposition == null ? null : With(reputation, factionId);
}
