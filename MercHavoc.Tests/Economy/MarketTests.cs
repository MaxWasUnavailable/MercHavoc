using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Tests.Economy;

public class MarketTests
{
    private const string Mech = "mech-guid";
    private const string Gun = "gun-guid";
    private const string Plate = "plate-guid";
    private const string Prototype = "prototype-guid";

    // Salvage is worth 10 Scrip and plasteel 50; vehicles at 8 times their research value, gear at 1.5 times.
    private static readonly PricingRules Rules = new(
        new Dictionary<string, int> { ["Salvage"] = 10, ["Plasteel"] = 50 },
        new Dictionary<ContentKind, double> { [ContentKind.Vehicle] = 8, [ContentKind.Equipment] = 1.5, [ContentKind.Module] = 1.5 },
        50, 0.5, new Dictionary<string, int>());

    private static readonly PriceBasis[] Items =
    [
        Basis(Mech, "Badger", ContentKind.Vehicle, [Cost("Salvage", 300)]),
        Basis(Gun, "MG7", ContentKind.Equipment, [Cost("Salvage", 100)]),
        Basis(Plate, "Plating", ContentKind.Module, [new ResourceAmount("Salvage", 500), new ResourceAmount("Plasteel", 25)]),
        Basis(Prototype, "Prototype", ContentKind.Equipment)
    ];

    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 30000,
        [
            new UnitSpec("Creaker", Mech, 1, [new WeaponFit(0, Gun)], []),
            new UnitSpec("Rattler", Mech, 0.5, [new WeaponFit(0, Gun), new WeaponFit(1, Gun)], [new ModuleFit(0, 0, Plate)])
        ],
        [new GearStock(Gun, 2), new GearStock(Prototype, 1)]);

    private static ResourceAmount[] Cost(string resource, int amount) => [new(resource, amount)];

    private static PriceBasis Basis(string item, string name, ContentKind kind, params ResourceAmount[][] notes) =>
        new(item, name, kind, notes);

    private static Market Market(PricingRules? rules = null) => new(Items, rules ?? Rules);

    private static readonly UnitLoadout GunnerLoadout = UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Gun), new WeaponFit(1, Gun)], Modules = [new ModuleFit(0, 0, Plate)] };

    private static Variant Variant(string id, UnitLoadout loadout, int? price = null, VariantAvailability availability = VariantAvailability.Market) =>
        new(id, $"Badger {id}", null, Mech, loadout, [availability], price);

    private static Market WithVariants(params Variant[] variants) => new(Items, Rules, variants);

    [Test]
    public void Prices_DeriveFromTheResearchValueTimesTheKindFactorRoundedToTheStep()
    {
        var market = Market();

        market.Find(Mech)!.Price.Should().Be(24000);
        market.Find(Gun)!.Price.Should().Be(1500);
        // 500 x 10 + 25 x 50 = 6250, x 1.5 = 9375, rounded to 9400.
        market.Find(Plate)!.Price.Should().Be(9400);
        market.SellPrice(market.Find(Gun)!).Should().Be(750);
    }

    [Test]
    public void Prices_UseTheMostExpensiveResearchNote()
    {
        var market = new Market([Basis(Gun, "MG7", ContentKind.Equipment, Cost("Salvage", 100), Cost("Salvage", 40))], Rules);

        market.Find(Gun)!.Price.Should().Be(1500);
    }

    [Test]
    public void Overrides_ReplaceTheDerivedPriceOrTakeTheItemOffTheMarket()
    {
        var market = Market(Rules with { Overrides = new Dictionary<string, int> { ["MECH-GUID"] = 18000, [Gun] = 0, [Prototype] = 5000 } });

        market.Find(Mech)!.Price.Should().Be(18000);
        market.Find(Gun).Should().BeNull();
        market.Find(Prototype)!.Price.Should().Be(5000);
    }

    [Test]
    public void SellPrice_NeverExceedsThePrice()
    {
        var market = Market(Rules with { Overrides = new Dictionary<string, int> { [Gun] = 10 } });

        market.SellPrice(market.Find(Gun)!).Should().Be(10);
    }

    [Test]
    public void ItemsWithoutResearchCostOrOverride_AreNotTraded()
    {
        var market = Market();

        market.Find(Prototype).Should().BeNull();
        market.Items.Should().HaveCount(3);
    }

    [Test]
    public void Buy_PaysScripAndPutsTheItemsInStock()
    {
        var company = Company.Found(Scenario);

        var entry = Market().Buy(company, Gun, 2);

        entry.Should().BeEquivalentTo(new { Kind = LedgerEntryKind.Purchase, Amount = -3000, Description = "Bought 2x MG7" });
        company.Funds.Should().Be(27000);
        company.Stock.Count(Gun).Should().Be(4);
    }

    [Test]
    public void Buy_IsRefusedWhenTheFundsDontCoverIt()
    {
        var company = Company.Found(Scenario);

        var buy = () => Market().Buy(company, Plate, 4);

        buy.Should().Throw<InvalidOperationException>().WithMessage("*37,600 Scrip*30,000*");
        company.Funds.Should().Be(30000);
        company.Stock.Count(Plate).Should().Be(0);
    }

    [Test]
    public void Trades_AreRefusedWhenAnAmountWouldExceedTheLargestCount()
    {
        var company = Company.Found(Scenario);
        var cheap = Market(Rules with { Overrides = new Dictionary<string, int> { [Gun] = 1 } });

        FluentActions.Invoking(() => Market().Buy(company, Gun, int.MaxValue)).Should().Throw<InvalidOperationException>().WithMessage("*too many*");
        FluentActions.Invoking(() => cheap.Buy(company, Gun, int.MaxValue - 1)).Should().Throw<InvalidOperationException>().WithMessage("*too many*");
        company.Funds.Should().Be(30000);
        company.Stock.Count(Gun).Should().Be(2);
    }

    [Test]
    public void Buy_IsRefusedForChassisAndUntradedItems()
    {
        var company = Company.Found(Scenario);

        FluentActions.Invoking(() => Market().Buy(company, Mech, 1)).Should().Throw<InvalidOperationException>().WithMessage("*chassis*");
        FluentActions.Invoking(() => Market().Buy(company, Prototype, 1)).Should().Throw<InvalidOperationException>().WithMessage("*doesn't trade*");
    }

    [Test]
    public void Sell_TakesTheItemsFromStockForTheSellPrice()
    {
        var company = Company.Found(Scenario);

        var entry = Market().Sell(company, Gun, 2);

        entry.Should().BeEquivalentTo(new { Kind = LedgerEntryKind.Sale, Amount = 1500, Description = "Sold 2x MG7" });
        company.Funds.Should().Be(31500);
        company.Stock.Count(Gun).Should().Be(0);
    }

    [Test]
    public void Sell_IsRefusedForMoreThanTheStockHolds()
    {
        var company = Company.Found(Scenario);

        var sell = () => Market().Sell(company, Gun, 3);

        sell.Should().Throw<InvalidOperationException>().WithMessage("*2x MG7*");
        company.Stock.Count(Gun).Should().Be(2);
        company.Funds.Should().Be(30000);
    }

    [Test]
    public void BuyUnit_PaysForTheChassisAndAddsABareUnitNamedAfterIt()
    {
        var company = Company.Found(Scenario);

        var unit = Market().BuyUnit(company, Mech);

        unit.Should().BeEquivalentTo(new { Id = 3, Name = "Badger", Chassis = Mech, Condition = 1.0 });
        unit.Loadout.Items.Should().BeEmpty();
        company.Units.Should().Contain(unit);
        company.Funds.Should().Be(6000);
        company.Ledger.Entries[^1].Should().BeEquivalentTo(new { Kind = LedgerEntryKind.Purchase, Amount = -24000, Description = "Bought unit #3 Badger" });
    }

    [Test]
    public void Variants_ArePricedAtTheirChassisPlusTheirItemsUnlessTheyFixAPrice()
    {
        var market = WithVariants(Variant("g2", GunnerLoadout), Variant("s1", UnitLoadout.Empty, 20000));

        // 24000 for the chassis, 2 x 1500 for the guns and 9400 for the plating.
        market.FindVariant("g2")!.Price.Should().Be(36400);
        market.FindVariant("s1")!.Price.Should().Be(20000);
        market.Variants.Select(offer => offer.Variant.Id).Should().Equal("g2", "s1");
    }

    [Test]
    public void Variants_WithAnUntradedItemAZeroPriceOrNotForTheMarket_AreNotSold()
    {
        var market = WithVariants(
            Variant("proto", UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Prototype)] }),
            Variant("gone", UnitLoadout.Empty, 0),
            Variant("story", UnitLoadout.Empty, availability: VariantAvailability.Scenarios));

        market.Variants.Should().BeEmpty();
        market.VariantProblems.Should().Equal("Variant 'proto' isn't for sale: its chassis or one of its items isn't traded");
    }

    [Test]
    public void Variants_WithAFixedPriceBelowWhatTheMarketPaysForTheirParts_AreNotSold()
    {
        // The market pays 12000 for the chassis, 2 x 750 for the guns and 4700 for the plating.
        var market = WithVariants(Variant("pump", GunnerLoadout, 18150), Variant("fair", GunnerLoadout, 18200));

        market.Variants.Select(offer => offer.Variant.Id).Should().Equal("fair");
        market.VariantProblems.Should().Equal("Variant 'pump' isn't for sale: its price 18150 is below the 18200 the market pays for its chassis and items");
    }

    [Test]
    public void BuyVariant_PaysAndAddsAUnitOfTheVariantWithItsLoadoutFitted()
    {
        var company = Company.Found(Scenario);

        var unit = WithVariants(Variant("g2", GunnerLoadout, 25000)).BuyVariant(company, "g2");

        unit.Should().BeEquivalentTo(new { Id = 3, Name = "Badger g2", Chassis = Mech, Condition = 1.0, Variant = "g2", Loadout = GunnerLoadout });
        company.Units.Should().Contain(unit);
        company.Stock.Count(Gun).Should().Be(2);
        company.Funds.Should().Be(5000);
        company.Ledger.Entries[^1].Should().BeEquivalentTo(new { Kind = LedgerEntryKind.Purchase, Amount = -25000, Description = "Bought unit #3 Badger g2" });
    }

    [Test]
    public void BuyVariant_IsRefusedWhenTheFundsDontCoverIt()
    {
        var company = Company.Found(Scenario);

        var buy = () => WithVariants(Variant("g2", GunnerLoadout)).BuyVariant(company, "g2");

        buy.Should().Throw<InvalidOperationException>().WithMessage("*36,400 Scrip*30,000*");
        company.Units.Should().HaveCount(2);
        company.Funds.Should().Be(30000);
    }

    [Test]
    public void SellUnit_PaysForTheChassisByConditionAndReturnsItsFittedItemsToStock()
    {
        var company = Company.Found(Scenario);

        var entry = Market().SellUnit(company, 2);

        // 24000 x 0.5 x 0.5 condition.
        entry.Should().BeEquivalentTo(new { Kind = LedgerEntryKind.Sale, Amount = 6000 });
        entry.Description.Should().Be("Sold unit #2 Rattler (Badger, 50% condition); 3 fitted items returned to stock");
        company.Units.Should().ContainSingle().Which.Id.Should().Be(1);
        company.Stock.Count(Gun).Should().Be(4);
        company.Stock.Count(Plate).Should().Be(1);
        company.Funds.Should().Be(36000);
    }

    [Test]
    public void SellUnit_IsRefusedForTheSelectedUnit()
    {
        var company = Company.Found(Scenario);

        var sell = () => Market().SellUnit(company, 1);

        sell.Should().Throw<InvalidOperationException>().WithMessage("*selected*");
        company.Units.Should().HaveCount(2);
        company.Funds.Should().Be(30000);
    }

    [Test]
    public void SellUnit_IsRefusedForAUnitInWork()
    {
        var company = Company.Found(Scenario);
        company.Refit(2, UnitLoadout.Empty, new RefitRates(2, 0), new EngineeringBay(1));

        var sell = () => Market().SellUnit(company, 2);

        sell.Should().Throw<InvalidOperationException>().WithMessage("*in work*");
        company.Units.Should().HaveCount(2);
    }

    [Test]
    public void BuyUnit_AfterSellingTheHighestNumberedUnit_DoesNotReuseItsId()
    {
        var company = Company.Found(Scenario);
        Market().SellUnit(company, 2);

        var unit = Market().BuyUnit(company, Mech);

        unit.Id.Should().Be(3);
    }

    [Test]
    public void Trading_IsRefusedOnceTheOutfitHasEnded()
    {
        var company = Company.Found(Scenario);
        company.Retire();

        var buy = () => Market().Buy(company, Gun, 1);

        buy.Should().Throw<InvalidOperationException>().WithMessage("*ended*");
    }
}
