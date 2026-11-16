using System.IO;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Tests.Economy;

public class EconomyFileTests
{
    private static string File(int perUnit = 400) => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "monthlyUpkeep": { "base": 1000, "perUnit": {{perUnit}}, "chassis": { "mech-guid": 900 } }
        }
        """;

    [Test]
    public void Parse_ReadsUpkeepRatesWithChassisOverrides()
    {
        var file = EconomyFile.Parse(File());

        file.Errors.Should().BeEmpty();
        var upkeep = file.Upkeep!;
        upkeep.ForUnit(new UnitSpec("Creaker", "MECH-GUID", 1, [], [])).Should().Be(900);
        upkeep.ForUnit(new UnitSpec("Pothole", "car-guid", 1, [], [])).Should().Be(400);
        upkeep.Base.Should().Be(1000);
    }

    [TestCase("{ \"schemaVersion\": 2 }", "schemaVersion 2")]
    [TestCase("{ \"schemaVersion\": 1, \"upkeep\": {} }", "upkeep")]
    [TestCase("{ \"schemaVersion\": 1 }", "monthlyUpkeep is missing")]
    public void Parse_RejectsBadFiles(string json, string error)
    {
        var file = EconomyFile.Parse(json);

        file.Upkeep.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [Test]
    public void Parse_RejectsNegativeRates()
    {
        var file = EconomyFile.Parse(File(perUnit: -1));

        file.Upkeep.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("perUnit");
    }

    [Test]
    public void ShippedFile_IsValid()
    {
        var file = EconomyFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "economy.json")));

        file.Errors.Should().BeEmpty();
        file.Upkeep.Should().NotBeNull();
    }
}
