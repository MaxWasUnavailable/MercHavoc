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
