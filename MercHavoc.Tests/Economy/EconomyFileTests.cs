using System.IO;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Economy;

public class EconomyFileTests
{
    private static string File(int perUnit = 400, int parallelJobs = 2, int destroyedSectionDays = 3) => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "monthlyUpkeep": { "base": 1000, "perUnit": {{perUnit}}, "chassis": { "mech-guid": 900 } },
          "refit": { "days": 2, "costPerItem": 150 },
          "repair": { "sectionCost": 1000, "armorCost": 200, "damagedSectionDays": 1, "destroyedSectionDays": {{destroyedSectionDays}}, "hullCost": 4000, "hullDays": 10 },
          "engineeringBay": { "parallelJobs": {{parallelJobs}} }
        }
        """;

    [Test]
    public void Parse_ReadsUpkeepRatesWithChassisOverrides()
    {
        var file = EconomyFile.Parse(File());

        file.Errors.Should().BeEmpty();
        var upkeep = file.Upkeep!;
        upkeep.ForChassis("MECH-GUID").Should().Be(900);
        upkeep.ForChassis("car-guid").Should().Be(400);
        upkeep.Base.Should().Be(1000);
        file.Refit.Should().Be(new RefitRates(2, 150));
        file.Repair.Should().Be(new RepairRates(1000, 200, 1, 3, 4000, 10));
        file.Bay.Should().Be(new EngineeringBay(2));
    }

    [Test]
    public void Parse_RejectsNegativeRepairRates()
    {
        var file = EconomyFile.Parse(File(destroyedSectionDays: -1));

        file.Repair.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("repair.destroyedSectionDays");
    }

    [TestCase("{ \"schemaVersion\": 2 }", "schemaVersion 2")]
    [TestCase("{ \"schemaVersion\": 1, \"upkeep\": {} }", "upkeep")]
    [TestCase("{ \"schemaVersion\": 1 }", "monthlyUpkeep is missing")]
    [TestCase("{ \"schemaVersion\": 1, \"monthlyUpkeep\": {} }", "refit is missing")]
    [TestCase("{ \"schemaVersion\": 1, \"monthlyUpkeep\": {}, \"refit\": {} }", "repair is missing")]
    [TestCase("{ \"schemaVersion\": 1, \"monthlyUpkeep\": {}, \"refit\": {}, \"repair\": {} }", "engineeringBay is missing")]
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
    public void Parse_RejectsABayWithoutJobs()
    {
        var file = EconomyFile.Parse(File(parallelJobs: 0));

        file.Bay.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("parallelJobs");
    }

    [Test]
    public void ShippedFile_IsValid()
    {
        var file = EconomyFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "economy.json")));

        file.Errors.Should().BeEmpty();
        file.Upkeep.Should().NotBeNull();
    }
}
