using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;

namespace MercHavoc.Core.Bases;

/// <summary>Adds general offers to each of the market's restocks; several add up (<see cref="OutfitBase.AddedOffers" />).</summary>
/// <param name="Units">The units and bare chassis added.</param>
/// <param name="Weapons">The weapons added.</param>
/// <param name="Modules">The modules added.</param>
/// <param name="Pieces">The chassis pieces added.</param>
public sealed record MarketOffersEffect(int Units, int Weapons, int Modules, int Pieces) : BaseEffect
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
    public override string Describe() =>
        $"Market offers: {string.Join(", ", Fields.Where(field => field.Count > 0).Select(field => $"+{field.Count} {field.Name}{(field.Count == 1 ? "" : "s")}"))}";

    /// <inheritdoc />
    internal override IEnumerable<string> Problems()
    {
        foreach (var (name, count) in Fields)
            if (count < 0)
                yield return $"{name}s can't be negative";
        if (Fields.All(field => field.Count == 0))
            yield return "needs at least one of units, weapons, modules, pieces";
    }
}
