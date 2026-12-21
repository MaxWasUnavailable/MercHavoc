using System.Collections.Generic;
using MercHavoc.Core.Economy;

namespace MercHavoc.Tests.Economy;

/// <summary>Stock rules for market tests: the shipped draft values, with slots, basics and weights to suit a test.</summary>
internal static class StockFixtures
{
    public static StockRules Rules(IReadOnlyList<string>? basics = null, int units = 5, int weapons = 7, int modules = 4, int pieces = 2,
        IReadOnlyDictionary<string, double>? weights = null) =>
        new(7,
            new Dictionary<ListingKind, int>
            {
                [ListingKind.Unit] = units, [ListingKind.Weapon] = weapons, [ListingKind.Module] = modules, [ListingKind.Piece] = pieces
            },
            new Dictionary<ListingKind, IReadOnlyList<int>>
            {
                [ListingKind.Unit] = [60000, 150000, 250000], [ListingKind.Weapon] = [4000, 8000, 20000], [ListingKind.Module] = [12000, 25000, 40000]
            },
            new Dictionary<int, IReadOnlyList<int>>
            {
                [2] = [75, 25, 0, 0], [3] = [55, 35, 10, 0], [4] = [40, 40, 20, 0], [5] = [25, 40, 30, 5],
                [6] = [15, 35, 40, 10], [7] = [10, 30, 40, 20], [8] = [10, 25, 40, 25]
            },
            [new QuantityRange(2, 4), new QuantityRange(1, 3), new QuantityRange(1, 2), new QuantityRange(1, 1)],
            new QuantityRange(1, 1), new QuantityRange(1, 2),
            0.6, 0.5, 3,
            weights ?? new Dictionary<string, double>(),
            basics ?? [],
            new FactionStockRules(4, 0.1, 2));
}
