using System.IO;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Tests.Economy;

public class MarketFileTests
{
    private static string File(double sellFraction = 0.5) => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "resourceValues": { "Salvage": 10, "Plasteel": 50 },
          "kindFactors": { "vehicle": 8, "Equipment": 1.5, "module": 1.5 },
          "roundTo": 50,
          "sellFraction": {{sellFraction}},
          "prices": { "mech-guid": 18000 }
        }
        """;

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
    }

    [TestCase("{ \"schemaVersion\": 2 }", "schemaVersion 2")]
    [TestCase("{ \"schemaVersion\": 1, \"price\": {} }", "price")]
    [TestCase("{ \"schemaVersion\": 1, \"kindFactors\": { \"tank\": 1 }, \"roundTo\": 50, \"sellFraction\": 0.5 }", "tank")]
    [TestCase("{ \"schemaVersion\": 1, \"roundTo\": 0, \"sellFraction\": 0.5 }", "roundTo")]
    public void Parse_RejectsBadFiles(string json, string error)
    {
        var file = MarketFile.Parse(json);

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [Test]
    public void Parse_RejectsASellFractionOutsideZeroToOne()
    {
        var file = MarketFile.Parse(File(sellFraction: 1.5));

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("sellFraction");
    }

    [Test]
    public void ShippedFile_IsValid()
    {
        var file = MarketFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "market.json")));

        file.Errors.Should().BeEmpty();
        file.Rules.Should().NotBeNull();
    }

    [Test]
    public void ShippedFile_FixesTheShieldModulePrices()
    {
        var file = MarketFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "market.json")));

        file.Rules!.Overrides.Should().Contain("e2176bc1-37c9-4681-b3f6-a71fb782a27a", 14000, "the Compact Shield's price is fixed")
            .And.Contain("529558b6-2c4f-4ec2-871d-7acf85dc2453", 24000, "the Shield Generator's price is fixed");
    }
}
