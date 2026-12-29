using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Tests.Economy;

public class MarketFileTests
{
    private const string Stock = """
        {
          "slots": { "units": 5, "weapons": 7, "modules": 4, "pieces": 2 },
          "grades": { "units": [60000, 150000, 250000], "weapons": [4000, 8000, 20000], "modules": [12000, 25000, 40000] },
          "gradeWeights": { "2": [75, 25, 0, 0], "3": [55, 35, 10, 0], "4": [40, 40, 20, 0], "5": [25, 40, 30, 5],
                            "6": [15, 35, 40, 10], "7": [10, 30, 40, 20], "8": [10, 25, 40, 25] },
          "quantities": { "gear": [[2, 4], [1, 3], [1, 2], [1, 1]], "units": [1, 1], "pieces": [1, 2] },
          "rarity": { "variant": 0.6, "itemVariant": 0.5 },
          "heldPieceFactor": 3,
          "weights": { "variant:rare": 0.2 },
          "basics": [ "variant:tt-boom-b0", "gun-guid" ],
          "factionStock": { "slots": 4, "discount": 0.1, "exclusiveWeight": 2 }
        }
        """;

    private static string File(double sellFraction = 0.5, double pieceSetFactor = 0.7, string stock = Stock) => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 2,
          "resourceValues": { "Salvage": 10, "Plasteel": 50 },
          "kindFactors": { "vehicle": 8, "Equipment": 1.5, "module": 1.5 },
          "roundTo": 50,
          "sellFraction": {{sellFraction}},
          "prices": { "mech-guid": 18000 },
          "stock": {{stock}},
          "pieceSetFactor": {{pieceSetFactor}}
        }
        """;

    private static MarketFile Shipped() =>
        MarketFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "market.json")));

    [Test]
    public void Parse_ReadsThePricingRules()
    {
        var file = MarketFile.Parse(File());

        file.Errors.Should().BeEmpty();
        var rules = file.Rules!;
        rules.ResourceValues.Should().Contain("Salvage", 10);
        rules.KindFactors.Should().Contain(ContentKind.Equipment, 1.5).And.HaveCount(3);
        rules.RoundTo.Should().Be(50);
        rules.SellFraction.Should().Be(0.5);
        rules.Overrides.Should().Contain("mech-guid", 18000);
        rules.PieceSetFactor.Should().Be(0.7);
    }

    [Test]
    public void Parse_ReadsTheStockRules()
    {
        var stock = MarketFile.Parse(File()).Stock!;

        stock.SlotsOf(ListingKind.Weapon).Should().Be(7);
        stock.SlotsOf(ListingKind.Piece).Should().Be(2);
        stock.Grade(ListingKind.Unit, 60000).Should().Be(1);
        stock.Grade(ListingKind.Weapon, 4050).Should().Be(2);
        stock.Grade(ListingKind.Module, 40050).Should().Be(4);
        stock.GradeWeightsAt(5).Should().Equal(25, 40, 30, 5);
        stock.Quantity(ListingKind.Weapon, 2).Should().Be(new QuantityRange(1, 3));
        stock.Quantity(ListingKind.Piece, 4).Should().Be(new QuantityRange(1, 2));
        stock.VariantRarity.Should().Be(0.6);
        stock.ItemVariantRarity.Should().Be(0.5);
        stock.HeldPieceFactor.Should().Be(3);
        stock.Weights.Should().Contain("variant:rare", 0.2);
        stock.Basics.Should().Equal("variant:tt-boom-b0", "gun-guid");
        stock.FactionStock.Should().Be(new FactionStockRules(4, 0.1, 2));
    }

    [TestCase("{ \"schemaVersion\": 1 }", "schemaVersion 1")]
    [TestCase("{ \"schemaVersion\": 2, \"price\": {} }", "price")]
    [TestCase("{ \"schemaVersion\": 2, \"kindFactors\": { \"tank\": 1 }, \"roundTo\": 50, \"sellFraction\": 0.5, \"pieceSetFactor\": 0.7, \"stock\": " + Stock + " }", "tank")]
    [TestCase("{ \"schemaVersion\": 2, \"roundTo\": 0, \"sellFraction\": 0.5, \"pieceSetFactor\": 0.7, \"stock\": " + Stock + " }", "roundTo")]
    [TestCase("{ \"schemaVersion\": 2, \"roundTo\": 50, \"sellFraction\": 0.5, \"pieceSetFactor\": 0.7 }", "stock")]
    public void Parse_RejectsBadFiles(string json, string error)
    {
        var file = MarketFile.Parse(json);

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [Test]
    public void Parse_RejectsASellFractionOutsideZeroToOne()
    {
        var file = MarketFile.Parse(File(sellFraction: 1.5, pieceSetFactor: 2));

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("sellFraction");
    }

    [TestCase("\"units\": 5,", "\"units\": -1,", "slots.units")]
    [TestCase("[4000, 8000, 20000]", "[4000, 20000, 8000]", "grades.weapons")]
    [TestCase("[4000, 8000, 20000]", "[4000, 8000]", "grades.weapons")]
    [TestCase(", \"8\": [10, 25, 40, 25]", "", "gradeWeights")]
    [TestCase("\"5\": [25, 40, 30, 5]", "\"5\": [25, 40, 30]", "gradeWeights '5'")]
    [TestCase("\"3\": [55, 35, 10, 0]", "\"3\": [0, 0, 0, 0]", "gradeWeights '3'")]
    [TestCase("[[2, 4], [1, 3], [1, 2], [1, 1]]", "[[2, 4], [3, 1], [1, 2], [1, 1]]", "quantities.gear")]
    [TestCase("\"pieces\": [1, 2]", "\"pieces\": [0, 2]", "quantities.pieces")]
    [TestCase("\"discount\": 0.1", "\"discount\": 0.6", "discount")]
    [TestCase("\"variant\": 0.6", "\"variant\": -0.6", "rarity")]
    [TestCase("[ \"variant:tt-boom-b0\", \"gun-guid\" ]", "[ \"gun-guid\", \"GUN-GUID\" ]", "basics")]
    public void Parse_RejectsBadStockRules(string from, string to, string error)
    {
        var file = MarketFile.Parse(File(stock: Stock.Replace(from, to)));

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [Test]
    public void Parse_RejectsAPieceSetFactorBelowTheSellFraction()
    {
        var file = MarketFile.Parse(File(pieceSetFactor: 0.4));

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("pieceSetFactor");
    }

    [TestCase("\"holderDiscount\": 0.3", "pieceSetFactor", Description = "0.7 less 30% is 0.49")]
    [TestCase("\"holderDiscount\": 0.25, \"contestedWeapons\": 1.6", "sectors.holderDiscount", Description = "a contested sector pays 80%")]
    [TestCase("\"contestedWeapons\": 1.9", "factionStock.discount")]
    [TestCase("\"contestedRepairs\": 0.9", "at least 1")]
    [TestCase("\"holderWeight\": -1", "holderWeight")]
    public void Parse_RejectsSectorRulesThatOpenALoop(string sectors, string error)
    {
        var file = MarketFile.Parse(File().Replace("\"sellFraction\"", $"\"sectors\": {{ {sectors} }}, \"sellFraction\""));

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [Test]
    public void ShippedFile_IsValid()
    {
        var file = Shipped();

        file.Errors.Should().BeEmpty();
        file.Rules.Should().NotBeNull();
        file.Stock.Should().NotBeNull();
    }

    [Test]
    public void ShippedFile_DrawsEighteenOffersARestockAndKeepsTwelveBasics()
    {
        var stock = Shipped().Stock!;

        new[] { ListingKind.Unit, ListingKind.Weapon, ListingKind.Module, ListingKind.Piece }.Select(stock.SlotsOf).Should().Equal(5, 7, 4, 2);
        stock.Basics.Should().HaveCount(12).And.Contain("variant:tt-boom-b0").And.Contain("variant:tuv-r0");
    }

    [Test]
    public void ShippedFile_FixesTheShieldModulePrices()
    {
        var file = Shipped();

        file.Rules!.Overrides.Should().Contain("e2176bc1-37c9-4681-b3f6-a71fb782a27a", 14000, "the Compact Shield's price is fixed")
            .And.Contain("529558b6-2c4f-4ec2-871d-7acf85dc2453", 24000, "the Shield Generator's price is fixed");
    }
}
