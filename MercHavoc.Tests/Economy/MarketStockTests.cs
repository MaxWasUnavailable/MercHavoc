using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Outfits;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Economy;

public class MarketStockTests
{
    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 30000,
        [new UnitSpec("Creaker", StockFixtures.Mech, 1, [], [])], []);

    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int>());

    private static readonly Market Market = StockFixtures.Market();

    private static Company Founded(long seed = 7, int restockDays = 7) => Company.Found(Scenario, BaseFixtures.Catalog, seed,StockFixtures.Settings(restockDays));

    [Test]
    public void ANewOutfit_DrawsRestockOneOnDayOne()
    {
        var company = Founded();

        Market.Restock(company, 2).Should().BeTrue();

        company.Market.RestockNumber.Should().Be(1);
        company.Market.RestockDay.Should().Be(1);
        company.Market.EntriesIn("").Should().Equal(StockDraw.Offers(Market.Pools(), Market.Stock, 2, company.ChassisPieces, 7, 1));
        Market.Restock(company, 2).Should().BeFalse();
    }

    [Test]
    public void Restock_DrawsAnewOnlyOnceARestockHasCome()
    {
        var company = Founded();
        Market.Restock(company, 2);
        company.Advance(6, Upkeep);
        Market.Restock(company, 2).Should().BeFalse("day 7 is before the second restock");

        company.Advance(3, Upkeep);

        Market.Restock(company, 2).Should().BeTrue();
        company.Market.Should().BeEquivalentTo(new { RestockNumber = 2, RestockDay = 8 });
    }

    [Test]
    public void Restock_UnderALongerInterval_KeepsTheEntriesUntilItsNextRestock()
    {
        var company = Founded();
        company.Advance(2, Upkeep);
        Market.Restock(company, 2);
        var drawn = company.Market.EntriesIn("").ToList();
        SettingFixtures.Catalog.Set(company.Settings, Market.RestockDaysSetting, "14");

        Market.Restock(company, 2).Should().BeTrue("the stock takes the new interval");

        company.Market.EntriesIn("").Should().Equal(drawn);
        company.Market.RestockDays.Should().Be(14);
        company.Market.NextRestock(company.Date).Should().Be(new CalendarDate(15));
        Market.Restock(company, 2).Should().BeFalse();
    }

    [Test]
    public void Restock_UnderAShorterInterval_KeepsTheEntries_AndDrawsAtItsNextRestock()
    {
        var company = Founded();
        company.Advance(9, Upkeep);
        Market.Restock(company, 2);
        var drawn = company.Market.EntriesIn("").ToList();
        SettingFixtures.Catalog.Set(company.Settings, Market.RestockDaysSetting, "3");

        Market.Restock(company, 2).Should().BeTrue("the stock takes the new interval");

        company.Market.EntriesIn("").Should().Equal(drawn, "day 10, the restock of today at the new interval, came before the change");
        company.Market.NextRestock(company.Date).Should().Be(new CalendarDate(13));
        Market.Restock(company, 2).Should().BeFalse();

        company.Advance(3, Upkeep);
        Market.Restock(company, 2).Should().BeTrue();
        company.Market.Should().BeEquivalentTo(new { RestockDay = 13, RestockDays = 3, RestockNumber = 2 });
        company.Market.EntriesIn("").Should().Equal(StockDraw.Offers(Market.Pools(), Market.Stock, 2, company.ChassisPieces, 7, 2));
    }

    [Test]
    public void EachRestock_HasANumberOfItsOwn_WhateverIntervalsTheSettingTakes()
    {
        var company = Founded();
        var numbers = new List<int>();
        foreach (var days in new[] { 7, 4, 7, 14, 1, 7, 10 })
        {
            SettingFixtures.Catalog.Set(company.Settings, Market.RestockDaysSetting, days.ToString());
            Market.Restock(company, 2);
            numbers.Add(company.Market.RestockNumber);
            company.Advance(15, Upkeep);
            Market.Restock(company, 2);
            numbers.Add(company.Market.RestockNumber);
        }

        numbers.Where((_, i) => i % 2 == 0).Skip(1).Should().Equal(numbers.Where((_, i) => i % 2 == 1).SkipLast(1), "a new interval alone draws nothing");
        numbers.Distinct().Should().BeInAscendingOrder().And.HaveCount(8);
    }

    [Test]
    public void Restock_LeavesTheStockOfAnOutfitThatHasEnded()
    {
        var company = Founded();
        company.Retire();

        Market.Restock(company, 2).Should().BeFalse();

        company.Market.RestockDay.Should().Be(0);
    }

    [Test]
    public void RestockNext_DrawsTheNextRestockNow_AndTheTimelineMovesPastIt()
    {
        var company = Founded();
        Market.Restock(company, 2);

        Market.RestockNext(company, 2);
        Market.RestockNext(company, 2);

        company.Market.Should().BeEquivalentTo(new { RestockDay = 15, RestockNumber = 3 });
        company.Market.EntriesIn("").Should().Equal(StockDraw.Offers(Market.Pools(), Market.Stock, 2, company.ChassisPieces, 7, 3));
        company.Upcoming(Upkeep).OfType<MarketRestock>().Single().Date.Should().Be(new CalendarDate(22));
        Market.Restock(company, 2).Should().BeFalse("the stock is ahead of today's restock");
    }

    [Test]
    public void Restock_DrawsTheSameStockForTheSameFoundingSeedAndRestock()
    {
        var first = Founded();
        var second = Founded();
        first.Advance(10, Upkeep);
        second.Advance(12, Upkeep);

        Market.Restock(first, 2);
        Market.Restock(second, 2);

        second.Market.EntriesIn("").Should().Equal(first.Market.EntriesIn(""));
    }

    [Test]
    public void Upcoming_ListsTheNextRestockOnceTheStockIsDrawn_AndWaitStopsThere()
    {
        var company = Founded();
        company.Upcoming(Upkeep).Should().NotContain(e => e is MarketRestock);
        Market.Restock(company, 2);

        company.Upcoming(Upkeep).Should().ContainSingle(e => e is MarketRestock).Which.Date.Should().Be(new CalendarDate(8));
        company.WaitUntilNextEvent(Upkeep).Should().BeEquivalentTo(new { To = new CalendarDate(8), Restock = new CalendarDate(8) });
        company.Advance(1, Upkeep).Restock.Should().BeNull("no restock comes on day 9");
        company.Upcoming(Upkeep).OfType<MarketRestock>().Single().Date.Should().Be(new CalendarDate(15));
    }

    [Test]
    public void Restock_TakesTheNewInterval_WhenItChangesOnTheDayOfTheLastDraw()
    {
        var company = Founded(restockDays: 3);
        Market.Restock(company, 2);

        SettingFixtures.Catalog.Set(company.Settings, Market.RestockDaysSetting, "7");

        Market.Restock(company, 2).Should().BeTrue();
        company.Market.RestockDays.Should().Be(7);
        company.Upcoming(Upkeep).OfType<MarketRestock>().Single().Date.Should().Be(new CalendarDate(8));
    }

    [Test]
    public void Restock_FollowsTheOutfitsInterval_AndKeepsTheEntriesWhenItChangesBeforeTheNextRestock()
    {
        var company = Founded(restockDays: 3);
        Market.Restock(company, 2);
        company.Upcoming(Upkeep).OfType<MarketRestock>().Single().Date.Should().Be(new CalendarDate(4));
        company.Advance(3, Upkeep);
        Market.Restock(company, 2).Should().BeTrue();
        company.Market.Should().BeEquivalentTo(new { RestockNumber = 2, RestockDay = 4 });

        var drawn = company.Market.EntriesIn("").ToList();
        SettingFixtures.Catalog.Set(company.Settings, Market.RestockDaysSetting, "7");

        Market.Restock(company, 2).Should().BeTrue("the stock takes the new interval");
        company.Market.Should().BeEquivalentTo(new { RestockDay = 4, RestockDays = 7 });
        company.Market.EntriesIn("").Should().Equal(drawn, "day 1, the restock of today at the new interval, is before the one the stock was drawn at");
        company.Upcoming(Upkeep).OfType<MarketRestock>().Single().Date.Should().Be(new CalendarDate(8));
    }

    [Test]
    public void Read_RestoresTheStockWithItsCountsLeft_AndAnUndrawnStockWithoutOne()
    {
        var company = Founded();
        Market.Restock(company, 2);
        var entry = company.Market.EntriesIn("")[0];
        company.Market.Take("", entry, 1);

        var read = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), BaseFixtures.Catalog).Company!;
        var undrawn = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(Founded())), BaseFixtures.Catalog).Company!;

        read.Market.Should().BeEquivalentTo(company.Market);
        read.Market.Find("", StockEntry.Offers, entry.Key)!.Count.Should().Be(entry.Count - 1);
        undrawn.Market.RestockDay.Should().Be(0);
    }

    // The MG7 is a basic; the stock offers 2 Cannons, a sold-out Plating, a Brute and a Badger G-2.
    private static (Market Market, Company Company) Stocked()
    {
        var market = StockFixtures.Market(StockFixtures.Rules(basics: [StockFixtures.Gun]));
        var company = Founded();
        company.Market.Restock(CalendarDate.First, 7, [
            new StockEntry(StockEntry.Offers, StockFixtures.Cannon, ListingKind.Weapon, 2),
            new StockEntry(StockEntry.Offers, StockFixtures.Plate, ListingKind.Module, 0),
            new StockEntry(StockEntry.Offers, StockFixtures.Brute, ListingKind.Unit, 1),
            new StockEntry(StockEntry.Offers, "variant:g2", ListingKind.Unit, 1),
            new StockEntry(StockEntry.Offers, "variant:story", ListingKind.Unit, 1)
        ]);
        return (market, company);
    }

    [Test]
    public void Sells_BasicsAndOffersWithACountLeft()
    {
        var (market, company) = Stocked();

        market.Sells(company, StockFixtures.Gun).Should().BeTrue();
        market.Sells(company, "CANNON-GUID").Should().BeTrue();
        market.Sells(company, StockFixtures.Plate).Should().BeFalse("it is sold out");
        market.Sells(company, StockFixtures.Mech).Should().BeFalse("it isn't in stock");
        market.Sells(company, "variant:story").Should().BeFalse("the market doesn't offer it");
    }

    [Test]
    public void Buy_TakesFromTheOffer_AndSellingDoesntAddToIt()
    {
        var (market, company) = Stocked();

        market.Buy(company, StockFixtures.Cannon, 2);
        market.Sell(company, StockFixtures.Cannon, 1);

        market.Offer(company, StockFixtures.Cannon)!.Count.Should().Be(0);
        company.Stock.Count(StockFixtures.Cannon).Should().Be(1);
        FluentActions.Invoking(() => market.Buy(company, StockFixtures.Cannon, 1)).Should().Throw<InvalidOperationException>().WithMessage("Sold out");
    }

    [Test]
    public void Buy_OfABasic_TakesAnyAmount()
    {
        var (market, company) = Stocked();

        market.Buy(company, StockFixtures.Gun, 10);

        company.Stock.Count(StockFixtures.Gun).Should().Be(10);
        market.Offer(company, StockFixtures.Gun).Should().BeNull();
    }

    [Test]
    public void Purchases_TheStockDoesntCover_AreRefusedAndChangeNothing()
    {
        var (market, company) = Stocked();

        FluentActions.Invoking(() => market.Buy(company, StockFixtures.Plate, 1)).Should().Throw<InvalidOperationException>().WithMessage("Sold out");
        FluentActions.Invoking(() => market.BuyUnit(company, StockFixtures.Mech)).Should().Throw<InvalidOperationException>().WithMessage("Not in stock");
        FluentActions.Invoking(() => market.Buy(company, StockFixtures.Cannon, 3)).Should().Throw<InvalidOperationException>().WithMessage("2 left");

        company.Funds.Should().Be(30000);
        company.Units.Should().HaveCount(1);
        market.Offer(company, StockFixtures.Cannon)!.Count.Should().Be(2);
    }

    [Test]
    public void Purchases_TheFundsDontCover_LeaveTheOfferAsItWas()
    {
        var (market, company) = Stocked();
        company.Ledger.Record(company.Date, LedgerEntryKind.Purchase, -25000, "Spent");

        FluentActions.Invoking(() => market.Buy(company, StockFixtures.Cannon, 1)).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => market.BuyUnit(company, StockFixtures.Brute)).Should().Throw<InvalidOperationException>();

        market.Offer(company, StockFixtures.Cannon)!.Count.Should().Be(2);
        market.Offer(company, StockFixtures.Brute)!.Count.Should().Be(1);
    }

    [Test]
    public void BuyUnitAndBuyVariant_TakeTheirOffer()
    {
        var (market, company) = Stocked();
        company.Ledger.Record(company.Date, LedgerEntryKind.Founding, 200000, "Grant");

        market.BuyUnit(company, StockFixtures.Brute);
        market.BuyVariant(company, "g2");

        company.Units.Should().HaveCount(3);
        market.Sells(company, StockFixtures.Brute).Should().BeFalse();
        FluentActions.Invoking(() => market.BuyVariant(company, "g2")).Should().Throw<InvalidOperationException>().WithMessage("Sold out");
    }
}
