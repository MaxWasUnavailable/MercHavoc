using System.Collections.Generic;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Items;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Tests.Outfits;

namespace MercHavoc.Tests.Economy;

/// <summary>
///     Stock rules for market tests (the shipped draft values, with slots, basics and weights to suit a test) and a market
///     of two chassis, two weapons, a module, two variants and an item variant on sale.
/// </summary>
internal static class StockFixtures
{
    public const string Mech = "mech-guid";
    public const string Brute = "brute-guid";
    public const string Gun = "gun-guid";
    public const string Cannon = "cannon-guid";
    public const string Plate = "plate-guid";

    public static readonly PricingRules Pricing = new(
        new Dictionary<string, int> { ["Salvage"] = 10 },
        new Dictionary<ContentKind, double> { [ContentKind.Vehicle] = 8, [ContentKind.Equipment] = 1.5, [ContentKind.Module] = 1.5 },
        50, 0.5, new Dictionary<string, int> { [Brute] = 200000, [Cannon] = 9000, [Plate] = 9400 }, 0.7);

    // The Badger costs 24,000, the MG7 1,500.
    public static readonly PriceBasis[] Items =
    [
        new(Mech, "Badger", ContentKind.Vehicle, [[new ResourceAmount("Salvage", 300)]]),
        new(Brute, "Brute", ContentKind.Vehicle, []),
        new(Gun, "MG7", ContentKind.Equipment, [[new ResourceAmount("Salvage", 100)]]),
        new(Cannon, "Cannon", ContentKind.Equipment, []),
        new(Plate, "Plating", ContentKind.Module, [])
    ];

    public static readonly UnitLoadout Guns = UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Gun), new WeaponFit(1, Gun)] };

    public static readonly Variant[] Variants =
    [
        new("s1", "Badger S-1", null, Mech, UnitLoadout.Empty, [VariantAvailability.Market]),
        new("g2", "Badger G-2", null, Mech, Guns, [VariantAvailability.Market]),
        new("story", "Badger Story", null, Mech, Guns, [VariantAvailability.Scenarios])
    ];

    public static readonly ItemVariant[] ItemVariants =
    [
        new("long", Gun, "Long MG7", ["trait"], [ItemVariantAvailability.Market], null, 3),
        new("wreck", Gun, "Wrecked MG7", ["trait"], [], null, 0.5)
    ];

    /// <summary>The market of the fixture items, variants and item variants at <paramref name="stock" />, or the draft stock rules.</summary>
    public static Market Market(StockRules? stock = null) => new(Items, Pricing, Variants, ItemVariants, stock ?? Rules());

    public static StockRules Rules(IReadOnlyList<string>? basics = null, int units = 5, int weapons = 7, int modules = 4, int pieces = 2,
        IReadOnlyDictionary<string, double>? weights = null) =>
        new(new Dictionary<ListingKind, int>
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

    /// <summary>An outfit's settings with a market restock every <paramref name="restockDays" /> days.</summary>
    public static OutfitSettings Settings(int restockDays = 7)
    {
        var settings = SettingFixtures.Catalog.Defaults();
        SettingFixtures.Catalog.Set(settings, Core.Economy.Market.RestockDaysSetting, restockDays.ToString());
        return settings;
    }

    /// <summary>Lets the restock of <paramref name="day" /> come, at one every <paramref name="restockDays" /> days, with <paramref name="entries" />.</summary>
    public static void Restock(this MarketStock stock, CalendarDate day, int restockDays, IEnumerable<StockEntry> entries)
    {
        stock.ComeTo(day, restockDays, new Dictionary<ListingKind, int>());
        stock.Fill("", entries);
    }
}
