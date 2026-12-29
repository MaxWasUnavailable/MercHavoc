using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Tests.Reputations;
using MercHavoc.Tests.Worlds;

namespace MercHavoc.Tests.Contracts;

public class ContractSheetTests
{
    [Test]
    public void Of_GroupsWhatCompletingAndFailingChange()
    {
        var sheet = ContractSheet.Of(AgainstRaiders(), [new ObjectiveLine("Destroy Radar", true), new ObjectiveLine("Destroy SAM", false)],
            Reputation(10, ("militia", 2), ("raiders", -8)), 4, [new SheetRow("Units", "Up to 6")], (WorldFixtures.World().Holder("hive")!, 1), 2);

        sheet.Select(s => (s.Kind, s.Title)).Should().Equal(
            (SheetSectionKind.Contract, "Gateway raid"), (SheetSectionKind.Employer, "Employer"), (SheetSectionKind.Target, "Target"),
            (SheetSectionKind.Objectives, "Objectives"),
            (SheetSectionKind.Completed, "If Completed"), (SheetSectionKind.Failed, "If Failed"));
        Rows(sheet, SheetSectionKind.Contract).Should().Equal(
            new SheetRow("Difficulty", "D5", StatusTone.Warning),
            new SheetRow("Type", "Strike"),
            new SheetRow("Location", "Dune Gateway"),
            new SheetRow("Travel", "2 days"),
            new SheetRow("Work", "3 days"));
        Rows(sheet, SheetSectionKind.Employer).Should().Equal(new SheetRow("", "Planetary Militia"), new SheetRow("", "Neutral"));
        Rows(sheet, SheetSectionKind.Target).Should().Equal(new SheetRow("", "Scrap raiders"), new SheetRow("", "Hunted", StatusTone.Alert),
            new SheetRow("Units", "Up to 6"));
        Rows(sheet, SheetSectionKind.Objectives).Should().Equal(
            new SheetRow("Objective", "Destroy Radar"), new SheetRow("Bonus", "Destroy SAM"), new SheetRow("Time Limit", "10 min"),
            new SheetRow("Squad", "Up to 1 squadmate"));
        Rows(sheet, SheetSectionKind.Completed).Should().Equal(
            new SheetRow("Pay", "7,000 Scrip"),
            new SheetRow("Per Bonus", "+500 Scrip"),
            new SheetRow("Salvage", "20%"),
            new SheetRow("Reputation", "+4", StatusTone.Good),
            new SheetRow("Militia", "+3", StatusTone.Good),
            new SheetRow("Raiders", "-2", StatusTone.Alert),
            new SheetRow("Front", "+1 HIVE"));
        Rows(sheet, SheetSectionKind.Failed).Should().Equal(
            new SheetRow("Reputation", "-3", StatusTone.Alert),
            new SheetRow("Militia", "-2", StatusTone.Alert),
            new SheetRow("Raiders", "-1", StatusTone.Alert));
    }

    [Test]
    public void Of_LeavesOutWhatTheContractDoesNotHave()
    {
        var contract = ContractFixtures.Contract() with { Stakes = new ContractStakes(3, 0, 0, 3, 0, 0) };

        var sheet = ContractSheet.Of(contract, [new ObjectiveLine("Destroy Radar", true)], Reputation(10), 4, []);

        Rows(sheet, SheetSectionKind.Contract).Select(r => r.Name).Should().Equal("Difficulty", "Location", "Travel", "Work");
        Rows(sheet, SheetSectionKind.Target).Should().ContainSingle();
        Rows(sheet, SheetSectionKind.Objectives).Select(r => r.Name).Should().Equal("Objective");
        Rows(sheet, SheetSectionKind.Completed).Select(r => r.Name).Should().Equal("Pay", "Salvage", "Militia");
        Rows(sheet, SheetSectionKind.Failed).Select(r => r.Name).Should().Equal("Reputation");
    }

    [Test]
    public void Of_ShowsTheAlliesBesideTheSquad()
    {
        var contract = AgainstRaiders() with { Allies = new ContractAllies(["a", "b", "b"], ["gate"]) };

        var sheet = ContractSheet.Of(contract, [], Reputation(10), 4, []);

        Rows(sheet, SheetSectionKind.Objectives).Should().ContainEquivalentOf(new SheetRow("Allied Support", "3 vehicles", StatusTone.Good));
    }

    [Test]
    public void Of_ShowsAChangeAsFarAsTheScoresGo()
    {
        var reputation = Reputation(1, ("militia", 8), ("raiders", -10));

        var sheet = ContractSheet.Of(AgainstRaiders(), [], reputation, 4, []);

        Rows(sheet, SheetSectionKind.Completed).Skip(2).Should().Equal(
            new SheetRow("Reputation", "+4", StatusTone.Good),
            new SheetRow("Militia", "+2", StatusTone.Good));
        Rows(sheet, SheetSectionKind.Failed).Should().Equal(
            new SheetRow("Reputation", "-1", StatusTone.Alert),
            new SheetRow("Militia", "-2", StatusTone.Alert));
    }

    [Test]
    public void Of_WithoutAnyLoss_HasNoFailedSection() =>
        ContractSheet.Of(ContractFixtures.Contract() with { Stakes = ContractStakes.None }, [], Reputation(), 4, [])
            .Select(s => s.Kind).Should().NotContain(SheetSectionKind.Failed);

    [Test]
    public void Of_AStagedContract_NamesTheStageOfEachObjective() =>
        Rows(ContractSheet.Of(ContractFixtures.Contract(),
                [new ObjectiveLine("Destroy Radar", true), new ObjectiveLine("Elimination", true, 2), new ObjectiveLine("Destroy SAM", false, 2)], Reputation(), 4, []), SheetSectionKind.Objectives)
            .Select(r => r.Name).Should().Equal("Stage 1", "Stage 2", "Stage 2 Bonus");

    [TestCase(0, "Main unit only")]
    [TestCase(1, "Up to 1 squadmate")]
    [TestCase(2, "Up to 2 squadmates")]
    public void Of_ASquadCap_IsARow(int squadmates, string value) =>
        Rows(ContractSheet.Of(ContractFixtures.Contract() with { MaxSquadmates = squadmates }, [], Reputation(), 4, []), SheetSectionKind.Objectives)
            .Should().ContainSingle(r => r.Name == "Squad").Which.Value.Should().Be(value);

    [TestCase("strike", 2, StatusTone.Normal)]
    [TestCase(ContractTemplate.DuelType, 2, StatusTone.Alert)]
    [TestCase(ContractTemplate.DuelType, 3, StatusTone.Normal)]
    public void Of_ASquadCapAboveTheOutfitsLimit_ShowsWhatItCanBring(string type, int squadLimit, StatusTone tone) =>
        Rows(ContractSheet.Of(ContractFixtures.Contract() with { Type = type, MaxSquadmates = 2 }, [], Reputation(), squadLimit, []), SheetSectionKind.Objectives)
            .Should().ContainSingle(r => r.Name == "Squad").Which.Should().Be(new SheetRow("Squad", squadLimit == 2 ? "Up to 1 squadmate" : "Up to 2 squadmates", tone));

    private static Contract AgainstRaiders() => ContractFixtures.Contract(600) with
    {
        Type = "strike", TargetId = "raiders", TargetName = "Scrap raiders", Difficulty = 5, MaxSquadmates = 1, Stakes = new ContractStakes(3, 2, 4, 3, 2, 1)
    };

    private static Reputation Reputation(int notoriety = 0, params (string Faction, int Standing)[] standings)
    {
        var shorts = new Dictionary<string, string> { ["militia"] = "the Militia", ["raiders"] = "the raiders" };
        var factions = ReputationFixtures.Rules.Factions.Select(f => shorts.TryGetValue(f.Id, out var name) ? f with { Short = name } : f).ToList();
        return new Reputation(ReputationFixtures.Rules with { Factions = factions }, notoriety, standings.ToDictionary(s => s.Faction, s => s.Standing), CalendarDate.First);
    }

    private static IReadOnlyList<SheetRow> Rows(IReadOnlyList<SheetSection> sheet, SheetSectionKind kind) => sheet.Single(s => s.Kind == kind).Rows;
}
