using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Items;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Outfits;
using MercHavoc.Tests.Variants;
using MercHavoc.Tests.Worlds;
using Newtonsoft.Json;
using static MercHavoc.Tests.Economy.FactionStockTests;
using static MercHavoc.Tests.Economy.StockFixtures;

namespace MercHavoc.Tests.Economy;

/// <summary>
///     The market by sector: its offers, whose stock it sells and its prices. The militia fields Badgers and carries MG7s;
///     the coalition has a stock of its own, and HIVE has none.
/// </summary>
public class SectorMarketTests
{
    private const int PiecesPerSet = 3;

    private static readonly StartingScenario Scenario = new("rich", "Rich", "", 900000, [], []);

    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int>());

    private static readonly Faction Coalition = Militia with { Id = "coalition", Units = [], Market = new FactionMarket(3, [Cannon]) };

    private static readonly SectorMarketRules Sectors = new(3, 0.1, 1.15, 1.15);

    private static readonly MarketPlace Canyons = new("canyons", new Holder("militia", [Militia]), false, SectorMarket.Plain);

    private static readonly MarketPlace Pass = Canyons with { Sector = "pass", Holder = new Holder("coalition", [Coalition]) };

    private static readonly MarketPlace Wastes = Canyons with { Sector = "wastes", Holder = new Holder("hive", []) };

    // One offer a kind, so what a sector leans towards shows in what is drawn.
    private static readonly Market Few = Open(Rules(basics: [], units: 1, weapons: 1, modules: 1, pieces: 1));

    private static Market Open(StockRules stock) =>
        new(StockFixtures.Items, Pricing with { Sectors = Sectors }, StockFixtures.Variants.Append(Budget), StockFixtures.ItemVariants, stock, _ => PiecesPerSet, [Militia, Coalition]);

    private static Company Founded(long seed = 7) => Company.Found(Scenario, BaseFixtures.Catalog, seed, Settings());

    [Test]
    public void EachSector_HasOffersOfItsOwn_KeptUntilTheRestock_WithWhatWasBoughtGone()
    {
        var company = Founded();
        Few.At(Canyons).Restock(company, 2).Should().BeTrue();
        var bought = Few.At(Canyons).OffersShelf(company).First(entry => entry.Kind == ListingKind.Weapon);
        Few.At(Canyons).Buy(company, bought.Key, bought.Count!.Value);
        var canyons = Few.At(Canyons).OffersShelf(company);

        Few.At(Pass).Restock(company, 2).Should().BeTrue("the outfit is there for the first time");
        company = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), BaseFixtures.Catalog).Company!;
        company.Advance(3, Upkeep);

        Few.At(Canyons).Restock(company, 2).Should().BeFalse();
        Few.At(Canyons).OffersShelf(company).Should().Equal(canyons).And.ContainSingle(entry => entry.State == ShelfState.SoldOut);
        company.Advance(4, Upkeep);
        Few.At(Canyons).Restock(company, 2).Should().BeTrue();
        Few.At(Canyons).OffersShelf(company).Should().NotContain(entry => entry.State == ShelfState.SoldOut);
        Enumerable.Range(1, 20).Count(seed => Drawn(Canyons, seed).SequenceEqual(Drawn(Wastes with { Holder = Canyons.Holder }, seed))).Should().BeLessThan(10);
    }

    private static List<string> Drawn(MarketPlace place, long seed)
    {
        var company = Founded(seed);
        Few.At(place).Restock(company, StockRules.HighestCeiling);
        return Few.At(place).OffersShelf(company).Select(entry => entry.Key).ToList();
    }

    [Test]
    public void Offers_LeanTowardsTheHoldersGear_AndWhatTheSectorHasMoreOf()
    {
        int Times(MarketPlace place, string key) => Enumerable.Range(1, 300).Count(seed => Drawn(place, seed).Contains(key));

        Times(Canyons, Gun).Should().BeGreaterThan(Times(Wastes, Gun) + 20, "the militia's Badgers carry MG7s");
        Times(Pass, Cannon).Should().BeGreaterThan(Times(Wastes, Cannon) + 20, "the coalition's stock has Cannons");
        var more = new SectorMarket(new Dictionary<ListingKind, int> { [ListingKind.Weapon] = 0, [ListingKind.Unit] = 2 }, new Dictionary<string, double> { [Mech] = 0 });
        Drawn(Wastes with { Market = more }, 7).Should().Contain([Brute, Plate, "piece:" + Brute]).And.HaveCount(3, "a Badger's weight counts for its variants and pieces");
    }

    [Test]
    public void AFactionsStock_IsSoldWhereItHolds_AndGoesWithTheHolderAtOnce()
    {
        var company = Founded();
        var reputation = Standing(8);
        var access = new FactionAccess("militia", reputation);
        Few.At(Canyons).Restock(company, 2);
        var entry = Few.At(Canyons).FactionShelves(company, reputation).Should().ContainSingle(shelf => shelf.SoldHere).Subject.Entries[0];

        var taken = Few.At(Canyons with { Holder = Pass.Holder });

        taken.Restock(company, 2).Should().BeFalse("the offers stay until the restock");
        taken.FactionShelves(company, reputation).Should().ContainSingle().Which.Should().BeEquivalentTo(new { Faction = Militia, SoldHere = false, Entries = new List<ShelfEntry>() });
        taken.Sells(company, entry.Key, access).Should().BeFalse();
        Few.At(Canyons).Sells(company, entry.Key, access).Should().BeTrue();
        Few.At(Canyons).Sells(company, entry.Key, new FactionAccess("militia", Standing(7))).Should().BeFalse("it asks for the standing it asks for anywhere");
        company.Market.EntriesIn("canyons").Should().Contain(e => e.List == "coalition", "the new holder's stock is there");
    }

    [Test]
    public void Prices_GoByTheHolderAndTheContest_ButABasicsDont()
    {
        var market = Open(Rules(basics: [Gun]));
        var contested = Pass with { Contested = true };

        market.At(Wastes).BuyPrice(Cannon).Should().Be(9000);
        market.At(Pass).BuyPrice(Cannon).Should().Be(8100);
        market.At(contested).BuyPrice(Cannon).Should().Be(9300, "9,000 less 10% and 15% more is 9,315");
        market.At(contested).BuyPrice(Cannon, true).Should().Be(9300, "the two discounts don't add up");
        market.At(contested).BuyPrice(Plate).Should().Be(9400, "only weapons cost more");
        market.At(contested).SellPrice(market.Find(Cannon)!).Should().Be(5200);
        market.At(Pass).SellPrice(market.Find(Cannon)!).Should().Be(4500);
        Places([Pass, Canyons, Wastes]).Select(place => market.At(place).BuyPrice(Gun)).Should().OnlyContain(price => price == 1500);
        Sectors.RepairsAt(contested).Should().Be(1.15);
        RepairQuote.For(new UnitInstance(1, "Badger", Mech, 0.5, UnitLoadout.Empty), new RepairRates(0, 0, 0, 0, 9000, 4, Factor: 1.15)).Cost.Should().Be(5175);
    }

    [Test]
    public void AUnit_SellsForTheSameInAContestedSector_LockedWeaponsToo()
    {
        var market = Open(Rules(basics: []));
        var fitted = UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Cannon)] };
        var unit = new UnitInstance(1, "Badger", Mech, 1, fitted, changes: ChassisChanges.None with { Locked = fitted });

        market.At(Pass with { Contested = true }).SellPrice(unit).Should().Be(market.At(Pass).SellPrice(unit),
            "a destroyed locked weapon is restored for half its list price, so it can't sell for more than that");
    }

    [Test]
    public void NoSale_PaysMoreThanTheCheapestPurchase() =>
        CheckNoSalePaysMore(Open(Rules(basics: [Gun, "variant:s1"])), Places([Canyons, Pass, Wastes]), _ => PiecesPerSet);

    [Test]
    [Explicit("Reads the game's items from a dump-items output named by " + DumpedMarket.Variable)]
    public void ShippedMarket_PaysForNoSaleMoreThanTheCheapestPurchase()
    {
        if (DumpedMarket.PathFromEnvironment() is not { } path)
        {
            Assert.Ignore($"Set {DumpedMarket.Variable} to the path of a dump-items output (items.json) to check the shipped market.");
            return;
        }

        var market = DumpedMarket.Open(path, VariantFixtures.ShippedBook(), FactionFixtures.ShippedFactions());
        var world = WorldFixtures.Shipped();
        CheckNoSalePaysMore(market, Places(world.Holders.Select(holder => new MarketPlace(holder.Id, holder, false, SectorMarket.Plain))), _ => 1);

        var known = market.Listings.SelectMany(listing => new[] { listing.Key, listing.Source, listing.Type }).ToHashSet();
        world.Sectors.SelectMany(sector => sector.Market.Weights.Keys).Should().OnlyContain(key => known.Contains(key));
    }

    [Test]
    public void ShippedSectors_AllHaveAsManyOffers()
    {
        var stock = MarketFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "market.json"))).Stock!;

        WorldFixtures.Shipped().Sectors.Should().OnlyContain(sector => stock.WithSlots(sector.Market.Slots).Slots.Values.Sum() == stock.Slots.Values.Sum());
    }

    // Each place, and the same one contested.
    private static List<MarketPlace> Places(IEnumerable<MarketPlace> places) => places.SelectMany(place => new[] { place, place with { Contested = true } }).ToList();

    // Every listing bought where it is cheapest, as an offer or from the holder's stock, and sold where each part of it sells
    // for most: gear, a unit at any condition with its locked items and the rest of its items on their own, and pieces one by
    // one or as the unit a set assembles.
    private static void CheckNoSalePaysMore(Market market, IReadOnlyList<MarketPlace> places, System.Func<string, int> piecesPerSet)
    {
        var markets = places.Select(market.At).ToList();
        market.Listings.Should().NotBeEmpty();
        foreach (var listing in market.Listings)
        {
            var cheapest = markets.Min(at => at.BuyPrice(listing.Key)!.Value);
            foreach (var at in markets.Where(at => at.FactionStocks.Any(stock => at.Place.IsHeldBy(stock.Faction.Id) && stock.Pool.Any(l => l.Key == listing.Key))))
                cheapest = System.Math.Min(cheapest, at.BuyPrice(listing.Key, true)!.Value);

            if (ListingKeys.Piece(listing.Key) is { } pieces)
            {
                markets.Max(at => at.PieceSellPrice(pieces)!.Value).Should().BeLessThanOrEqualTo(cheapest, listing.Key);
                Most(new UnitInstance(1, "", pieces, 1, UnitLoadout.Empty)).Should().BeLessThanOrEqualTo(piecesPerSet(pieces) * cheapest, listing.Key);
            }
            else if (listing.Kind != ListingKind.Unit)
                Item(listing.Key).Should().BeLessThanOrEqualTo(cheapest, listing.Key);
            else
            {
                var variant = ListingKeys.Variant(listing.Key) is { } id ? market.FindVariant(id)!.Variant : null;
                foreach (var condition in new[] { 1, 0.99, 0.5, 0.01, 0 })
                    Most(new UnitInstance(1, "", variant?.Chassis ?? listing.Key, condition, variant?.Loadout ?? UnitLoadout.Empty, changes: variant?.Changes))
                        .Should().BeLessThanOrEqualTo(cheapest, listing.Key);
            }
        }

        int Item(string item) => market.Find(item) is { } traded ? markets.Max(at => at.SellPrice(traded)) : 0;
        int Most(UnitInstance unit) => markets.Max(at => at.SellPrice(unit)!.Value) + unit.Changes.Unlocked(unit.Loadout).Sum(Item);
    }
}
