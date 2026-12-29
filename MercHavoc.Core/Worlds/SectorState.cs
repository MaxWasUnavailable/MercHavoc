using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Worlds;

/// <summary>Who has a sector in the war.</summary>
/// <param name="Sector">The sector.</param>
/// <param name="Holder">Who holds it.</param>
/// <param name="Contest">The attack on it, or null for none.</param>
/// <param name="RestUntil">The week (<see cref="War.Week" />) from which it can be attacked again; 0 when no front has ended there.</param>
public sealed record SectorState(Sector Sector, Holder Holder, SectorContest? Contest, int RestUntil = 0)
{
    /// <summary>True when the faction <paramref name="factionId" /> belongs to its holder.</summary>
    public bool IsHeldBy(string factionId) => Holder.Includes(factionId);

    /// <summary>True when the faction <paramref name="factionId" /> belongs to its attacker.</summary>
    public bool IsAttackedBy(string factionId) => Contest?.By.Includes(factionId) == true;
}

/// <summary>How many sectors each holder holds unchallenged, and how many are fought over.</summary>
/// <param name="Held">The holders with their sectors, in the order the world names them.</param>
/// <param name="Contested">The contested sectors.</param>
public sealed record SectorTally(IReadOnlyList<(Holder Holder, int Sectors)> Held, int Contested)
{
    /// <summary>The tally of <paramref name="world" />'s sectors in the <paramref name="states" /> by sector id.</summary>
    public static SectorTally Of(World world, IReadOnlyDictionary<string, SectorState> states)
    {
        var named = world.Sectors.SelectMany(s => new[] { s.Holder, s.Contest?.By }).OfType<Holder>().Distinct();
        return new SectorTally(named.Select(h => (h, states.Values.Count(s => s.Contest == null && s.Holder.Id == h.Id))).ToList(),
            states.Values.Count(s => s.Contest != null));
    }
}
