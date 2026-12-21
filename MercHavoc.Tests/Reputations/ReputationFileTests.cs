using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Reputations;

namespace MercHavoc.Tests.Reputations;

public class ReputationFileTests
{
    [Test]
    public void Parse_ReadsNotorietyStandingAndTheEasySlot()
    {
        var file = ReputationFixtures.Parse();

        file.Errors.Should().BeEmpty();
        var rules = file.Rules!;
        rules.Notoriety.Max.Should().Be(30);
        rules.Notoriety.Ceilings.Should().Equal(new CeilingStep(0, 2), new CeilingStep(6, 3), new CeilingStep(20, 5));
        rules.Notoriety.Stakes.Should().Equal(new NotorietyStakes(4, 3), new NotorietyStakes(3, 4), new NotorietyStakes(2, 5));
        rules.Standing.Should().BeEquivalentTo(new { Cap = 10, MarketPreview = 5, MarketAccess = 8 });
        rules.Standing.FailureFactors.Should().Equal(new Dictionary<string, double> { ["defence"] = 1.5, ["duel"] = 0.5 });
        rules.Standing.Bands[0].Should().BeEquivalentTo(new StandingBand("Hunted", -10, [0, 1], 0.5, Hostility.KillSquad));
        rules.Standing.Bands[2].Should().BeEquivalentTo(new StandingBand("Neutral", -4, [1], 1, Hostility.None));
        rules.EasySlot.Should().Be(new EasySlotRules(4, 3, new NotorietyStakes(1, 6), 1));
        rules.Faction("raiders").Should().NotBeNull();
    }

    [TestCase("\"schemaVersion\": 1", "\"schemaVersion\": 2", "schemaVersion 2")]
    [TestCase("\"marketAccess\"", "\"marketAcces\"", "marketAcces")]
    [TestCase("\"marketAccess\": 8", "\"marketAccess\": 11", "marketAccess")]
    [TestCase("\"marketPreview\": 5,", "", "marketPreview is missing")]
    [TestCase("\"marketPreview\": 5", "\"marketPreview\": 9", "marketPreview")]
    [TestCase("{ \"from\": 0, \"difficulty\": 2 }", "{ \"from\": 1, \"difficulty\": 2 }", "start from 0")]
    [TestCase("\"from\": 6, \"difficulty\": 3", "\"from\": 6, \"difficulty\": 2", "ceilings must rise")]
    [TestCase("\"max\": 30", "\"max\": 10", "above notoriety.max")]
    [TestCase("\"from\": 20, \"difficulty\": 5", "\"from\": 20, \"difficulty\": 11", "from 1 to 10")]
    [TestCase("\"completed\": 4", "\"completed\": -4", "notoriety.stakes")]
    [TestCase("\"cap\": 10", "\"cap\": 12", "lowest standing")]
    [TestCase("\"duel\": 0.5", "\"duels\": 0.5", "'duels'")]
    [TestCase("\"duel\": 0.5", "\"duel\": 0", "'duel'")]
    [TestCase("\"from\": -7", "\"from\": -4", "bands must rise")]
    [TestCase("\"from\": -4", "\"from\": 11", "above standing.cap")]
    [TestCase("\"Hostile\"", "\"Hunted\"", "used twice")]
    [TestCase("\"offers\": [0, 1]", "\"offers\": [0, 0]", "offers")]
    [TestCase("\"pay\": 0.5", "\"pay\": 0", "pay")]
    [TestCase("\"kill-squad\"", "\"death-squad\"", "death-squad")]
    [TestCase("\"belowCeiling\": 3", "\"belowCeiling\": 4", "belowCeiling")]
    [TestCase("\"maxStandingGain\": 1", "\"maxStandingGain\": -1", "maxStandingGain")]
    [TestCase("\"notoriety\": { \"completed\": 1, \"failed\": 6 }, ", "", "easySlot")]
    public void Parse_ReportsProblems(string valid, string broken, string error)
    {
        var file = ReputationFixtures.Parse(ReputationFixtures.Json.Replace(valid, broken));

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [Test]
    public void Parse_WithoutFailureFactors_HasNone()
    {
        var file = ReputationFixtures.Parse(ReputationFixtures.Json.Replace("\"failureFactors\": { \"defence\": 1.5, \"duel\": 0.5 },", ""));

        file.Errors.Should().BeEmpty();
        file.Rules!.Standing.FailureFactors.Should().BeEmpty();
    }

    [Test]
    public void ShippedFile_IsValid()
    {
        var file = ReputationFixtures.Shipped();

        file.Errors.Should().BeEmpty();
        file.Rules!.Factions.Where(f => f.Opposition != null).Select(f => (f.Id, f.Opposition)).Should().BeEquivalentTo(new (string, FactionOpposition?)[]
        {
            ("militia", new FactionOpposition(5, 2, null)),
            ("uee", new FactionOpposition(5, 2, null)),
            ("coalition", new FactionOpposition(5, 2, null)),
            ("raiders", new FactionOpposition(5, 2, 10)),
            ("hive-industrial", new FactionOpposition(5, 2, 7)),
            ("hive-haven", new FactionOpposition(5, 2, 7)),
        });
    }
}
