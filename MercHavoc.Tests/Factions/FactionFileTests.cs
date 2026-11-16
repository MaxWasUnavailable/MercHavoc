using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Factions;

namespace MercHavoc.Tests.Factions;

public class FactionFileTests
{
    [Test]
    public void Parse_ReadsEmploymentRelationsAndCatalogues()
    {
        var file = FactionFile.Parse(FactionFixtures.Files());

        file.Errors.Should().BeEmpty();
        var factions = file.Factions!;
        factions.Select(f => f.Id).Should().Equal("industrial", "haven", "militia", "broker");
        var militia = factions.Single(f => f.Id == "militia");
        militia.Employment.Should().Be(new FactionEmployment(1.0, 3, 2));
        militia.IsHostileTo("haven").Should().BeTrue();
        var industrial = factions.Single(f => f.Id == "industrial");
        industrial.IsEmployer.Should().BeFalse();
        industrial.IsHostileTo("haven").Should().BeFalse();
        industrial.Relations["haven"].Should().Be(FactionRelation.Allied);
        industrial.Unit("workhands").Should().BeEquivalentTo(new CatalogueUnit("workhands", "Industrial_Defense_Workhand_Small", 3, 1, ["swarm"], 24));
        industrial.Unit("scavenger")!.Should().BeEquivalentTo(new { MinDifficulty = 7, MaxPerForce = 1 });
        industrial.Squads.Should().ContainSingle().Which.Should().BeEquivalentTo(new CatalogueSquad("duel-pair", ["duel-2"], ["slagger", "bastion", "lifter"]));
    }

    [Test]
    public void Parse_ReportsBadEntriesAndReferences()
    {
        var file = FactionFile.Parse(FactionFixtures.Files(json => json
            .Replace("\"roles\": [\"scout\"]", "\"roles\": [\"sniper\"]")
            .Replace("\"tier\": 4", "\"tier\": 5")
            .Replace("[\"slagger\", \"bastion\", \"lifter\"]", "[\"slagger\", \"auger\"]")
            .Replace("\"broker\": \"hostile\"", "\"broker\": \"friendly\"")
            .Replace("\"haven\": \"hostile\" }", "\"pirates\": \"hostile\" }")));

        file.Factions.Should().BeNull();
        file.Errors.Should().HaveCount(6)
            .And.Contain(e => e.Contains("'swarf'") && e.Contains("sniper"))
            .And.Contain(e => e.Contains("'scavenger'") && e.Contains("tier"))
            .And.Contain(e => e.Contains("duel-pair") && e.Contains("auger"))
            .And.Contain(e => e.Contains("haven.json") && e.Contains("friendly"))
            .And.Contain(e => e.Contains("'militia'") && e.Contains("pirates"))
            .And.Contain(e => e.Contains("'broker'") && e.Contains("pirates"));
    }

    [Test]
    public void Parse_ReportsAFactionIdUsedTwice()
    {
        var file = FactionFile.Parse(FactionFixtures.Files().Append(("copy.json", FactionFixtures.Militia)));

        file.Errors.Should().ContainSingle().Which.Should().Contain("'militia'").And.Contain("2 files");
    }

    [Test]
    public void ShippedFiles_ParseAndLeaveTheMisleadingGroupsOut()
    {
        var file = FactionFile.Parse(FactionFixtures.ShippedFiles());

        file.Errors.Should().BeEmpty();
        var factions = file.Factions!;
        var groups = factions.SelectMany(f => f.Units).Select(u => u.Group).ToList();
        groups.Should().OnlyHaveUniqueItems().And.NotContain(["Haven_Defense_Warden", "Industrial_Defense_Scavenger-RK"]);
        factions.Single(f => f.Id == "hive-haven").Unit("warden")!.Group.Should().Be("Haven_Reinforcement_Warden");
        factions.Where(f => f.Units.Count > 0).Select(f => f.Id).Should().BeEquivalentTo("hive-industrial", "hive-haven");
        factions.Where(f => f.IsEmployer).Should().HaveCount(6)
            .And.OnlyContain(f => f.IsHostileTo("hive-industrial") && f.IsHostileTo("hive-haven"));
    }
}
