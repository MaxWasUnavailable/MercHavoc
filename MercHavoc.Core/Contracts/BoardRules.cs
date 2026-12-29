using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Worlds;

namespace MercHavoc.Core.Contracts;

/// <summary>The offers a contract board has at one distance from the outfit.</summary>
/// <param name="Offers">How many offers.</param>
/// <param name="Days">The days to the farthest of them, beyond the ring before; null for any distance.</param>
public sealed record BoardRing(int Offers, int? Days = null);

/// <summary>How many times as often a faction turns up on the board by what its side has of a contract's sector.</summary>
/// <param name="Holder">An employer in a sector it holds.</param>
/// <param name="Attacker">An employer in one it attacks.</param>
/// <param name="Target">A target in one it holds or attacks.</param>
public sealed record BoardWeights(int Holder, int Attacker, int Target)
{
    /// <summary>The weight of the employer <paramref name="factionId" /> in <paramref name="sector" />; 1 without a sector.</summary>
    public int OfEmployer(string factionId, SectorState? sector) =>
        sector == null ? 1 : sector.IsHeldBy(factionId) ? Holder : sector.IsAttackedBy(factionId) ? Attacker : 1;

    /// <summary>The weight of the target <paramref name="factionId" /> in <paramref name="sector" />; 1 without a sector.</summary>
    public int OfTarget(string factionId, SectorState? sector) =>
        sector != null && (sector.IsHeldBy(factionId) || sector.IsAttackedBy(factionId)) ? Target : 1;
}

/// <summary>The frontline contracts on a board: one for each contested sector near the outfit, the nearest first.</summary>
/// <param name="Offers">The most of them.</param>
/// <param name="Days">The days to the farthest sector that has one.</param>
public sealed record BoardFrontline(int Offers, int Days);

/// <summary>What a contract board holds and how long it stays up.</summary>
/// <param name="Rings">Its offers by distance, nearest first; the last ring takes any distance.</param>
/// <param name="RenewDays">The age in days at which it makes way for a new one while no contract is accepted.</param>
public sealed record BoardRules(IReadOnlyList<BoardRing> Rings, int RenewDays)
{
    /// <summary>What holding and attacking a sector counts for; nothing if left out.</summary>
    public BoardWeights Weights { get; init; } = new(1, 1, 1);

    /// <summary>Its frontline contracts, which take places of their ring; none if left out.</summary>
    public BoardFrontline Frontline { get; init; } = new(0, 0);

    /// <summary>The offers on a board.</summary>
    public int Size => Rings.Sum(r => r.Offers);

    /// <summary>The index of the ring that takes offers <paramref name="days" /> from the outfit.</summary>
    public int RingOf(int days) => Rings.TakeWhile(r => r.Days < days).Count();

    /// <summary>What is wrong with the rules, or nothing.</summary>
    internal IEnumerable<string> Problems()
    {
        if (Rings.Count == 0 || Rings.Any(r => r.Offers < 1))
            yield return "board.rings must have a ring, and each ring at least 1 of offers";
        else if (Rings[Rings.Count - 1].Days != null || Rings.Take(Rings.Count - 1).Any(r => r.Days is null or < 0)
                                                     || Rings.Zip(Rings.Skip(1), (near, far) => far.Days <= near.Days).Any(wrong => wrong))
            yield return "every ring of board.rings but the last must have days, more than the ring before, and the last none";
        if (RenewDays < 1)
            yield return "board.renewDays must be at least 1";
        if (Weights.Holder < 1 || Weights.Attacker < 1 || Weights.Target < 1)
            yield return "board.weights must have holder, attacker and target, each at least 1";
        if (Frontline.Offers < 0 || Frontline.Days < 0)
            yield return "board.frontline must have offers and days, neither negative";
    }
}
