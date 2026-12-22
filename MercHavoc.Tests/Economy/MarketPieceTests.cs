using System;
using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Economy;

public class MarketPieceTests
{
    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 30000,
        [new UnitSpec("Creaker", StockFixtures.Mech, 1, [], [])], []);

    private static readonly ChassisPiece Badger = new(StockFixtures.Mech);
    private static readonly ChassisPiece BadgerG2 = new(StockFixtures.Mech, "g2");

    // A Badger set is 3 pieces and a Brute set 4: a Badger piece costs 24,000 x 0.7 / 3 = 5,600, a Brute piece 35,000.
    // The stock offers 2 Badger pieces.
    private static (Market Market, Company Company) Stocked()
    {
        var market = new Market(StockFixtures.Items, StockFixtures.Pricing, StockFixtures.Variants, StockFixtures.ItemVariants, StockFixtures.Rules(),
            chassis => chassis == StockFixtures.Mech ? 3 : 4);
        var company = Company.Found(Scenario, BaseFixtures.Catalog, 7);
        company.Market.Restock(CalendarDate.First, 7, [new StockEntry(StockEntry.Offers, ListingKeys.OfPiece(StockFixtures.Mech), ListingKind.Piece, 2)]);
        return (market, company);
    }

    [Test]
    public void PiecePrice_IsTheSetFactorOfTheChassisPriceShared_AndTheMarketPaysItsSellFraction()
    {
        var (market, _) = Stocked();

        market.PiecePrice(StockFixtures.Mech).Should().Be(5600);
        market.PiecePrice(StockFixtures.Brute).Should().Be(35000);
        market.PieceSellPrice(StockFixtures.Mech).Should().Be(2800);
        market.PiecePrice(StockFixtures.Gun).Should().BeNull("a weapon has no pieces");
        market.PiecePrice("unknown").Should().BeNull();
    }

    [Test]
    public void BuyingAFullSet_CostsMoreThanTheMarketPaysForTheUnitItAssembles()
    {
        var (market, company) = Stocked();

        (3 * market.PiecePrice(StockFixtures.Mech)).Should().BeGreaterThan(market.SellPrice(company.Units[0])!.Value);
    }

    [Test]
    public void BuyPieces_AddsPlainPiecesAndTakesThemFromTheOffer()
    {
        var (market, company) = Stocked();

        var entry = market.BuyPieces(company, StockFixtures.Mech, 2);

        entry.Should().BeEquivalentTo(new { Kind = LedgerEntryKind.Purchase, Amount = -11200, Description = "Bought 2x Badger piece" });
        company.Funds.Should().Be(30000 - 11200);
        company.ChassisPieces.Count(Badger).Should().Be(2);
        market.Offer(company, ListingKeys.OfPiece(StockFixtures.Mech))!.Count.Should().Be(0);
        FluentActions.Invoking(() => market.BuyPieces(company, StockFixtures.Mech, 1)).Should().Throw<InvalidOperationException>().WithMessage("Sold out");
    }

    [Test]
    public void BuyPieces_TheStockOrFundsDontCover_AreRefusedAndChangeNothing()
    {
        var (market, company) = Stocked();
        company.Ledger.Record(company.Date, LedgerEntryKind.Purchase, -20000, "Spent");

        FluentActions.Invoking(() => market.BuyPieces(company, StockFixtures.Brute, 1)).Should().Throw<InvalidOperationException>().WithMessage("Not in stock");
        FluentActions.Invoking(() => market.BuyPieces(company, StockFixtures.Mech, 2)).Should().Throw<InvalidOperationException>().WithMessage("*costs*");
        FluentActions.Invoking(() => market.BuyPieces(company, StockFixtures.Gun, 1)).Should().Throw<InvalidOperationException>();

        company.Funds.Should().Be(10000);
        company.ChassisPieces.Items.Should().BeEmpty();
        market.Offer(company, ListingKeys.OfPiece(StockFixtures.Mech))!.Count.Should().Be(2);
    }

    [Test]
    public void SellPieces_PaysThePlainPiecesSellPrice_ForVariantPiecesToo_AndLeavesTheOffers()
    {
        var (market, company) = Stocked();
        company.ChassisPieces.Add(Badger, 2);
        company.ChassisPieces.Add(BadgerG2, 1);

        var entry = market.SellPieces(company, BadgerG2, 1);
        market.SellPieces(company, Badger, 2);

        entry.Should().BeEquivalentTo(new { Kind = LedgerEntryKind.Sale, Amount = 2800, Description = "Sold 1x Badger G-2 piece" });
        company.Funds.Should().Be(30000 + 3 * 2800);
        company.ChassisPieces.Items.Should().BeEmpty();
        market.Offer(company, ListingKeys.OfPiece(StockFixtures.Mech))!.Count.Should().Be(2);
        FluentActions.Invoking(() => market.SellPieces(company, Badger, 1)).Should().Throw<InvalidOperationException>().WithMessage("*0x Badger piece*");
    }
}
