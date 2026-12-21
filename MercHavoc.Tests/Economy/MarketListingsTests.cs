using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Items;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Tests.Economy;

public class MarketListingsTests
{
    private const string Mech = "mech-guid";
    private const string Brute = "brute-guid";
    private const string Gun = "gun-guid";
    private const string Cannon = "cannon-guid";
    private const string Plate = "plate-guid";

    private static readonly PricingRules Rules = new(
        new Dictionary<string, int> { ["Salvage"] = 10 },
        new Dictionary<ContentKind, double> { [ContentKind.Vehicle] = 8, [ContentKind.Equipment] = 1.5, [ContentKind.Module] = 1.5 },
        50, 0.5, new Dictionary<string, int> { [Brute] = 200000, [Cannon] = 9000, [Plate] = 9400 });

    // The Badger costs 24,000, the MG7 1,500.
    private static readonly PriceBasis[] Items =
    [
        new(Mech, "Badger", ContentKind.Vehicle, [[new ResourceAmount("Salvage", 300)]]),
        new(Brute, "Brute", ContentKind.Vehicle, []),
        new(Gun, "MG7", ContentKind.Equipment, [[new ResourceAmount("Salvage", 100)]]),
        new(Cannon, "Cannon", ContentKind.Equipment, []),
        new(Plate, "Plating", ContentKind.Module, [])
    ];

    private static readonly UnitLoadout Guns = UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Gun), new WeaponFit(1, Gun)] };

    private static readonly Variant[] Variants =
    [
        new("s1", "Badger S-1", null, Mech, UnitLoadout.Empty, [VariantAvailability.Market]),
        new("g2", "Badger G-2", null, Mech, Guns, [VariantAvailability.Market]),
        new("story", "Badger Story", null, Mech, Guns, [VariantAvailability.Scenarios])
    ];

    private static readonly ItemVariant[] ItemVariants =
    [
        new("long", Gun, "Long MG7", ["trait"], [ItemVariantAvailability.Market], null, 3),
        new("wreck", Gun, "Wrecked MG7", ["trait"], [], null, 0.5)
    ];

    private static Market Market(StockRules? stock = null) => new(Items, Rules, Variants, ItemVariants, stock ?? StockFixtures.Rules());

    private static Listing Of(Market market, string key) => market.Listings.Single(listing => listing.Key == key);

    [Test]
    public void Listings_AreGradedByPriceInTheBandsOfTheirKind()
    {
        var market = Market();

        Of(market, Mech).Should().Be(new Listing(Mech, ListingKind.Unit, 1, 1));
        Of(market, Brute).Grade.Should().Be(3);
        Of(market, Gun).Should().Be(new Listing(Gun, ListingKind.Weapon, 1, 1));
        Of(market, "item:long").Grade.Should().Be(2, "it costs 4,500");
        Of(market, Cannon).Grade.Should().Be(3);
        Of(market, Plate).Should().Be(new Listing(Plate, ListingKind.Module, 1, 1));
        Of(market, "variant:g2").Grade.Should().Be(1, "it costs 27,000");
    }

    [Test]
    public void Pieces_AreListedForEachTradedChassisAtItsGrade()
    {
        var market = Market();

        Of(market, "piece:mech-guid").Should().Be(new Listing("piece:mech-guid", ListingKind.Piece, 1, 1));
        Of(market, "piece:brute-guid").Grade.Should().Be(3);
    }

    [Test]
    public void Rarity_IsLowerForVariantsButTheStockBuildAndForItemVariants_UnlessTheRulesWeighAListing()
    {
        var market = Market();
        var weighed = Market(StockFixtures.Rules(weights: new Dictionary<string, double> { ["VARIANT:G2"] = 0.2 }));

        Of(market, "variant:s1").Rarity.Should().Be(1, "it is the Badger's stock build");
        Of(market, "variant:g2").Rarity.Should().Be(0.6);
        Of(market, "item:long").Rarity.Should().Be(0.5);
        Of(weighed, "variant:g2").Rarity.Should().Be(0.2);
    }

    [Test]
    public void Listings_LeaveOutWhatTheMarketDoesntOffer()
    {
        var keys = Market().Listings.Select(listing => listing.Key);

        keys.Should().NotContain(["variant:story", "item:wreck"]);
    }

    [Test]
    public void Pools_AreTheListingsOfEachKindLessTheBasicsAndTheExcludedBuilds()
    {
        var market = Market(StockFixtures.Rules(basics: [Gun, "variant:s1"]));

        var pools = market.Pools(["variant:g2"]);

        pools[ListingKind.Unit].Select(listing => listing.Key).Should().BeEquivalentTo(Mech, Brute);
        pools[ListingKind.Weapon].Select(listing => listing.Key).Should().BeEquivalentTo(Cannon, "item:long");
        pools[ListingKind.Module].Select(listing => listing.Key).Should().Equal(Plate);
        pools[ListingKind.Piece].Should().HaveCount(2);
    }

    [Test]
    public void Basics_ThatTheMarketDoesntOffer_AreProblems()
    {
        var market = Market(StockFixtures.Rules(basics: [Gun, "variant:story", "nothing"]));

        market.Basics.Should().Equal(Gun);
        market.Problems.Should().Contain(["Basic 'variant:story' isn't for sale", "Basic 'nothing' isn't for sale"]);
    }
}
