using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Tests.Forces;
using MercHavoc.Tests.Reputations;

namespace MercHavoc.Tests.Contracts;

public class ForceIntelTests
{
    // Boards per ceiling and standing band.
    private const int Boards = 25;

    private static readonly IReadOnlyList<string> Weights = ["Light", "Medium", "Heavy", "Elite"];

    private static readonly IReadOnlyList<CatalogueUnit> Catalogue =
    [
        new("one", "One", 1, 1, ["line"], 5),
        new("medium", "Medium", 1, 2, ["line"], 20),
        new("elite", "Elite", 1, 4, ["boss"], 200),
        new("trio", "Trio", 3, 3, ["line"], 20) { UnitTier = 2 }
    ];

    [TestCase(6, "Up to 6")]
    [TestCase(7, "7 to 12")]
    [TestCase(12, "7 to 12")]
    [TestCase(13, "13 or more")]
    public void Level1_GivesARoughStrengthAlone(int units, string strength) =>
        Rows(Force([Spawn(units)], Wave(Spawn(3))), 1).Should().Equal($"Units {strength}");

    [TestCase(4, "Up to 4")]
    [TestCase(5, "5 to 6")]
    [TestCase(6, "5 to 6")]
    [TestCase(7, "7 to 9")]
    [TestCase(9, "7 to 9")]
    [TestCase(10, "10 to 13")]
    [TestCase(13, "10 to 13")]
    [TestCase(14, "14 or more")]
    public void Level2_NarrowsTheStrengthAndAddsTheHeaviest(int units, string strength) =>
        Rows(Force([Spawn(units)], Wave(Spawn(3))), 2).Should().Equal($"Units {strength}", "Heaviest Light");

    [TestCase(4, "Up to 4")]
    [TestCase(5, "Up to 9")]
    [TestCase(10, "Up to 15")]
    [TestCase(16, "Up to 30")]
    [TestCase(30, "Up to 30")]
    [TestCase(31, "Up to 60")]
    [TestCase(61, "Up to 90")]
    public void Level3_AddsTheReinforcementsAndTheirHeaviest(int units, string total) =>
        Rows(Force([Spawn(5)], Wave(Spawn(units))), 3).Should().Equal("Units 5 to 6", "Heaviest Light", $"Reinforcements {total}", "Their Heaviest Light");

    [Test]
    public void Reinforcements_CountEveryFiringAndRespawn()
    {
        var respawn = new ForceRespawn(2, 30);

        Total(Force([Spawn(4)])).Should().Be("None");
        Total(Force([Spawn(4)], Wave(Spawn(4), 3), Wave(Spawn(1), 4))).Should().Be("Up to 30");
        Total(Force([Spawn(4) with { Respawn = respawn }])).Should().Be("Up to 9");
        Total(Force([Spawn(4)], Wave(Spawn(2) with { Respawn = respawn }, 2))).Should().Be("Up to 15");
        Total(Force([Spawn(4)], Wave(Spawn(1), null))).Should().Be("Endless");
        Total(Force([Spawn(4) with { Respawn = new ForceRespawn(null, 30) }])).Should().Be("Endless");
    }

    [Test]
    public void GroupsOfSeveral_CountAllTheirUnits_AndWeighAsTheHeaviestOfThem() =>
        Rows(Force([Spawn(2, "Trio", "One")], Wave(Spawn(1, "Elite")), Wave(Spawn(1))), 3).Should()
            .Equal("Units 7 to 9", "Heaviest Medium", "Reinforcements Up to 4", "Their Heaviest Elite");

    [Test]
    public void WithTheMapsOwnSpawning_OnlyAnUnknownStrengthIsShown()
    {
        Rows(null, 3).Should().Equal("Units Unknown");
        Rows(Force([Spawn(5)], Wave(Spawn(3))) with { Ambient = true }, 3).Should().Equal("Units Unknown");
    }

    [Test]
    public void AUnitGroupTheCatalogueLacks_MakesItsCountUnknown()
    {
        Rows(Force([Spawn(5)], Wave(Spawn(1, "Stranger"))), 3).Should().Equal("Units 5 to 6", "Heaviest Light", "Reinforcements Unknown");
        Rows(Force([Spawn(1, "One", "Stranger")], Wave(Spawn(1))), 3).Should().Equal("Units Unknown", "Reinforcements Up to 4", "Their Heaviest Light");
    }

    [Test]
    public void ADuel_ShowsItsHeaviestAlone()
    {
        var duel = ContractFixtures.Contract() with { Type = ContractTemplate.DuelType, Force = Force([Spawn(2, "Medium")]) };

        Texts(ForceIntel.Of(duel, 1, Catalogue)).Should().BeEmpty();
        Texts(ForceIntel.Of(duel, 3, Catalogue)).Should().Equal("Heaviest Medium");
    }

    [Test]
    public void WithoutSensors_NothingIsShown() => Rows(Force([Spawn(5)]), 0).Should().BeEmpty();

    [Test]
    public void ShippedContent_IsShownTrulyOnEveryBoard()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var forces = ForceFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "forces.json")), contracts).Content!;
        var recipes = ForceRecipeFixtures.Shipped(contracts).Content!;
        var generator = new ContractGenerator(contracts, contracts.Templates, forces, recipes, TwistFixtures.Shipped(contracts, recipes).Content!, 4);
        var rules = ReputationFixtures.Shipped().Rules!;
        var posted = (
            from step in rules.Notoriety.Ceilings
            from band in rules.Standing.Bands
            let reputation = new Reputation(rules, step.From, rules.Factions.ToDictionary(f => f.Id, _ => band.From), CalendarDate.First)
            from seed in Enumerable.Range(0, Boards)
            from contract in generator.GenerateBoard(seed, contracts.BoardSize, reputation)
            select contract).ToList();

        posted.Should().Contain(c => c.Hostility == Hostility.KillSquad).And.Contain(c => c.Type == ContractTemplate.DuelType)
            .And.Contain(c => c.Twist != null && c.Twist.Label == null).And.Contain(c => c.Force!.Ambient).And.Contain(c => c.Force!.Origin == null)
            .And.Contain(c => !c.Force!.Ambient && !c.Force.IsFinite);
        foreach (var contract in posted)
        foreach (var level in Enumerable.Range(1, ForceIntel.MaxLevel))
            ShouldBeTrue(contract, level, contracts.Faction(contract.Force!.Faction)!.Units);
    }

    // Reads the rows back and compares them with the force's units, counted one by one.
    private static void ShouldBeTrue(Contract contract, int level, IReadOnlyList<CatalogueUnit> catalogue)
    {
        var rows = ForceIntel.Of(contract, level, catalogue);
        var because = $"contract {contract.Id} ({contract.TemplateId}, {contract.Force!.Id}) reads {string.Join(", ", Texts(rows))} at level {level}";
        if (contract.Force.Ambient)
        {
            Texts(rows).Should().Equal(["Units Unknown"], because);
            return;
        }

        var start = Fielded(contract.Force.Start, catalogue)!;
        if (contract.Type == ContractTemplate.DuelType)
        {
            rows.Should().HaveCount(level == 1 ? 0 : 1, because);
            contract.Force.Reinforcements.Should().BeEmpty(because);
        }
        else
        {
            rows[0].Name.Should().Be("Units", because);
            Holds(rows[0].Value, start.Sum(u => u.Units)).Should().BeTrue(because);
        }

        if (level >= 2)
            rows.First(r => r.Name == "Heaviest").Value.Should().Be(Heaviest(start), because);
        if (level < 3 || contract.Type == ContractTemplate.DuelType)
            return;

        var later = rows.SkipWhile(r => r.Name != "Reinforcements").ToList();
        var respawns = contract.Force.Start.Where(s => s.Respawn != null).SelectMany(s => Enumerable.Repeat(s, s.Respawn!.Times ?? 1));
        var reinforcements = contract.Force.Reinforcements.SelectMany(r => Enumerable.Repeat(r.Spawn, (r.Times ?? 1) * (1 + (r.Spawn.Respawn?.Times ?? 0))));
        var waves = Fielded(respawns.Concat(reinforcements), catalogue);
        if (waves == null || waves.Count == 0)
        {
            later.Should().ContainSingle(because).Which.Value.Should().Be(waves == null ? "Unknown" : "None", because);
            return;
        }

        (later[0].Value == "Endless").Should().Be(!contract.Force.IsFinite, because);
        if (contract.Force.IsFinite)
            Holds(later[0].Value, waves.Sum(u => u.Units)).Should().BeTrue(because);
        later[1].Should().Be(new SheetRow("Their Heaviest", Heaviest(waves)), because);
    }

    private static List<CatalogueUnit>? Fielded(IEnumerable<ForceSpawn> spawns, IReadOnlyList<CatalogueUnit> catalogue)
    {
        var units = spawns.SelectMany(s => Enumerable.Repeat(s.Groups, s.Count)).SelectMany(groups => groups).Select(g => catalogue.SingleOrDefault(u => u.Group == g)).ToList();
        return units.Contains(null) ? null : units.Select(u => u!).ToList();
    }

    // A range is true of the count and holds others too.
    private static bool Holds(string range, int count)
    {
        var numbers = Regex.Matches(range, "[0-9]+").Select(m => int.Parse(m.Value)).ToList();
        var (from, to) = range.StartsWith("Up to") ? (0, numbers[0]) : range.EndsWith("or more") ? (numbers[0], int.MaxValue) : (numbers[0], numbers[1]);
        return from < to && from <= count && count <= to;
    }

    private static string Heaviest(IReadOnlyList<CatalogueUnit> units) => Weights[units.OrderByDescending(u => u.UnitTier).First().UnitTier - 1];

    private static ForceSpawn Spawn(int count, params string[] groups) =>
        ForceFixtures.Spawn() with { Count = count, Groups = groups.Length == 0 ? ["One"] : groups };

    private static ForceReinforcement Wave(ForceSpawn spawn, int? times = 1) => new(spawn, new ForceTrigger(ForceTriggerKind.EverySeconds, 60), times, 0, null);

    private static ContractForce Force(IReadOnlyList<ForceSpawn> start, params ForceReinforcement[] reinforcements) =>
        ForceFixtures.Force() with { Start = start, Reinforcements = reinforcements };

    private static IEnumerable<string> Rows(ContractForce? force, int level) =>
        Texts(ForceIntel.Of(ContractFixtures.Contract() with { Force = force }, level, Catalogue));

    private static string Total(ContractForce force) =>
        ForceIntel.Of(ContractFixtures.Contract() with { Force = force }, 3, Catalogue).Single(r => r.Name == "Reinforcements").Value;

    private static IEnumerable<string> Texts(IEnumerable<SheetRow> rows) => rows.Select(r => $"{r.Name} {r.Value}");
}
