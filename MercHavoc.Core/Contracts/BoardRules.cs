using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Contracts;

/// <summary>The offers a contract board has at one distance from the outfit.</summary>
/// <param name="Offers">How many offers.</param>
/// <param name="Days">The days to the farthest of them, beyond the ring before; null for any distance.</param>
public sealed record BoardRing(int Offers, int? Days = null);

/// <summary>What a contract board holds and how long it stays up.</summary>
/// <param name="Rings">Its offers by distance, nearest first; the last ring takes any distance.</param>
/// <param name="RenewDays">The age in days at which it makes way for a new one while no contract is accepted.</param>
public sealed record BoardRules(IReadOnlyList<BoardRing> Rings, int RenewDays)
{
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
    }
}
