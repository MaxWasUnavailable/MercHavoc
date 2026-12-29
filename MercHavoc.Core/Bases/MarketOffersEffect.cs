using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;

namespace MercHavoc.Core.Bases;

/// <summary>
///     Adds general offers (<see cref="OutfitBase.AddedOffers" />) and candidates for hire
///     (<see cref="OutfitBase.AddedCandidates" />) to each of the market's restocks; several add up.
/// </summary>
/// <param name="Units">The units and bare chassis added.</param>
/// <param name="Weapons">The weapons added.</param>
/// <param name="Modules">The modules added.</param>
/// <param name="Pieces">The chassis pieces added.</param>
/// <param name="Pilots">The candidates for hire added.</param>
public sealed record MarketOffersEffect(int Units, int Weapons, int Modules, int Pieces, int Pilots = 0) : BaseEffect
{
    private IEnumerable<(string Name, int Count)> Fields => [("unit", Units), ("weapon", Weapons), ("module", Modules), ("piece", Pieces)];

    /// <summary>The offers of <paramref name="kind" /> added.</summary>
    public int Of(ListingKind kind) => kind switch
    {
        ListingKind.Unit => Units,
        ListingKind.Weapon => Weapons,
        ListingKind.Module => Modules,
        ListingKind.Piece => Pieces,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of listing")
    };

    /// <inheritdoc />
    public override string Describe()
    {
        var total = Fields.Sum(field => field.Count);
        var offers = $"+{total} market offer{(total == 1 ? "" : "s")}";
        var pilots = $"+{Pilots} pilot{(Pilots == 1 ? "" : "s")} for hire";
        return Pilots == 0 ? offers : total == 0 ? pilots : $"{offers}, {pilots}";
    }

    /// <inheritdoc />
    internal override IEnumerable<string> Problems()
    {
        var fields = Fields.Append(("pilot", Pilots)).ToList();
        foreach (var (name, count) in fields)
            if (count < 0)
                yield return $"{name}s can't be negative";
        if (fields.All(field => field.Item2 == 0))
            yield return "needs at least one of units, weapons, modules, pieces, pilots";
    }
}
