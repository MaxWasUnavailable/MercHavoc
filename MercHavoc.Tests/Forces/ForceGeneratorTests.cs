using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Forces;
using MercHavoc.Tests.Factions;

namespace MercHavoc.Tests.Forces;

public class ForceGeneratorTests
{
    private static readonly ForceRecipes Recipes = ForceRecipeFixtures.Content();
    private static readonly ForceGenerator Generator = new(Recipes);
    private static readonly IReadOnlyList<Faction> Factions = FactionFixtures.Factions();

    private static Faction Faction(string id) => Factions.Single(f => f.Id == id);

    private static IEnumerable<(Faction Faction, int Difficulty, ContractForce? Force)> Garrisons(string faction) =>
        from difficulty in Enumerable.Range(1, 10)
        from seed in Enumerable.Range(0, 100)
        select (Faction(faction), difficulty, Generator.Generate(Recipes.Recipe("garrison")!, Faction(faction), difficulty, new SeededRandom(seed)));

    [TestCase("industrial")]
    [TestCase("haven")]
    public void Generate_KeepsTheBudgetCeilingAndGuardrailsWithTheFactionsOwnUnits(string faction)
    {
        var forces = Garrisons(faction).ToList();

        forces.Should().OnlyContain(f => f.Force != null);
        foreach (var (owner, difficulty, force) in forces)
        {
            var units = owner.Units.ToDictionary(u => u.Group);
            var band = Recipes.Band(difficulty);
            System.Func<ForceSpawn, int> Units = s => s.Count * s.Groups.Sum(g => units[g].Units);

            force!.Faction.Should().Be(owner.Id);
            force.Start.Concat(force.Reinforcements.Select(r => r.Spawn)).SelectMany(s => s.Groups).Should()
                .OnlyContain(g => units.ContainsKey(g) && units[g].Tier <= band.Ceiling && units[g].MinDifficulty <= difficulty);
            var startThreat = force.Start.Sum(s => s.Count * s.Groups.Sum(g => units[g].Threat));
            startThreat.Should().BeLessThanOrEqualTo(Recipes.Budget.At(difficulty));
            force.Origin.Should().Be(new ForceOrigin("garrison", "Garrison with reinforcements", force.Start.Sum(s => s.Count), force.Start.Sum(Units), startThreat));
            force.Origin!.StartUnits.Should().BeInRange(3, 24);
            force.Origin.StartSquads.Should().BeLessThanOrEqualTo(6);
            force.Reinforcements.Should().OnlyContain(r => Units(r.Spawn) <= 10 && (r.Spawn.Entry != ForceEntry.Pod || r.Spawn.Count <= 2));
        }

        forces.Select(f => string.Join(",", f.Force!.Start.SelectMany(s => s.Groups))).Distinct().Should().HaveCountGreaterThan(3);
    }

    [Test]
    public void Generate_FieldsAHumanFactionsVariantsByDifficulty()
    {
        var raiders = FactionFixtures.HumanFactions().Single(f => f.Id == "raiders");
        var units = raiders.Units.ToDictionary(u => u.Group);
        var garrison = Recipes.Recipe("garrison")!;

        var forces = (from difficulty in Enumerable.Range(1, 10)
            from seed in Enumerable.Range(0, 50)
            select (Difficulty: difficulty, Force: Generator.Generate(garrison, raiders, difficulty, new SeededRandom(seed)))).ToList();

        forces.Should().OnlyContain(f => f.Force != null && f.Force.Faction == "raiders");
        foreach (var (difficulty, force) in forces)
        {
            var groups = force!.Start.Concat(force.Reinforcements.Select(r => r.Spawn)).SelectMany(s => s.Groups).ToList();
            groups.Should().OnlyContain(g => ForceUnit.Variant(g) != null && units.ContainsKey(g) && units[g].Tier <= Recipes.Band(difficulty).Ceiling &&
                                             units[g].MinDifficulty <= difficulty);
            force.Origin!.StartThreat.Should().BeLessThanOrEqualTo(Recipes.Budget.At(difficulty));
        }

        double Threat(int from, int to) => forces.Where(f => f.Difficulty >= from && f.Difficulty <= to).Average(f => f.Force!.Origin!.StartThreat);
        Threat(9, 10).Should().BeGreaterThan(Threat(1, 2) * 2);
        forces.Where(f => f.Force!.Start.Concat(f.Force.Reinforcements.Select(r => r.Spawn)).Any(s => s.Groups.Contains(ForceUnit.OfVariant("buster-h1-line"))))
            .Select(f => f.Difficulty).Should().NotBeEmpty().And.OnlyContain(d => d >= 4);
    }

    [Test]
    public void Generate_KeepsTheStartWithinItsBandsUnitCap()
    {
        var recipes = ForceRecipeFile.Parse(ForceRecipeFixtures.Json.Replace("{ \"max\": 2, \"ceiling\": 2,", "{ \"max\": 2, \"ceiling\": 2, \"maxStartUnits\": 4,"),
            Contracts.ContractFixtures.Parse().Content!).Content!;
        var generator = new ForceGenerator(recipes);
        int Units(int difficulty, int seed) => generator.Generate(recipes.Recipe("garrison")!, Faction("industrial"), difficulty, new SeededRandom(seed))!.Origin!.StartUnits;

        Enumerable.Range(0, 100).Select(seed => Units(2, seed)).Should().OnlyContain(units => units >= 3 && units <= 4);
        Enumerable.Range(0, 100).Select(seed => Units(3, seed)).Should().Contain(units => units > 4);
    }

    [Test]
    public void Generate_SpendsTheThreatTheBandsUnitCapLeavesOnCostlierUnits()
    {
        var raiders = FactionFixtures.HumanFactions().Single(f => f.Id == "raiders");
        var groups = raiders.Units.ToDictionary(u => u.Id, u => u.Group);
        List<ContractForce?> Forces(string band)
        {
            var json = ForceRecipeFixtures.With(ForceRecipeFixtures.Json.Replace("{ \"max\": 2, \"ceiling\": 2,", band), """
                    { "id": "line", "label": "Line", "missionTypes": [], "start": [ { "pattern": "patrol", "share": 1.0 } ] },
                """);
            var recipes = ForceRecipeFile.Parse(json, Contracts.ContractFixtures.Parse().Content!).Content!;
            var generator = new ForceGenerator(recipes);
            return Enumerable.Range(0, 50).Select(seed => generator.Generate(recipes.Recipe("line")!, raiders, 2, new SeededRandom(seed))).ToList();
        }

        var uncapped = Forces("{ \"max\": 2, \"ceiling\": 2,");
        var capped = Forces("{ \"max\": 2, \"ceiling\": 2, \"maxStartUnits\": 3,");

        uncapped.Should().OnlyContain(f => f != null).And.Contain(f => f!.Origin!.StartUnits > 3);
        capped.Should().OnlyContain(f => f != null && f.Start.Count == 1 && f.Start[0].Count == 1);
        capped.Average(f => f!.Origin!.StartThreat).Should().BeGreaterThan(0.75 * uncapped.Average(f => f!.Origin!.StartThreat));
        capped.Should().Contain(f => f!.Start[0].Groups.SequenceEqual(new[] { groups["uhlan"], groups["uhlan"], groups["scout-car"] }));
    }

    [Test]
    public void Generate_KeepsTheTierASlotNamesWhenSpendingTheThreatTheBandsUnitCapLeaves()
    {
        var raiders = FactionFixtures.HumanFactions().Single(f => f.Id == "raiders");
        var tier1 = raiders.Units.Where(u => u.Tier == 1).Select(u => u.Group).ToList();
        var json = ForceRecipeFixtures.With(ForceRecipeFixtures.Json.Replace("{ \"max\": 2, \"ceiling\": 2,", "{ \"max\": 2, \"ceiling\": 2, \"maxStartUnits\": 3,")
            .Replace("{ \"role\": \"line\" }, { \"role\": \"line\" }, { \"role\": [\"scout\", \"swarm\"], \"optional\": true }",
                "{ \"role\": \"line\", \"tier\": 1 }, { \"role\": \"line\", \"tier\": 1 }, { \"role\": \"line\", \"tier\": 1 }"), """
                { "id": "line", "label": "Line", "missionTypes": [], "start": [ { "pattern": "patrol", "share": 1.0 } ] },
            """);
        var recipes = ForceRecipeFile.Parse(json, Contracts.ContractFixtures.Parse().Content!).Content!;
        var generator = new ForceGenerator(recipes);

        var forces = Enumerable.Range(0, 50).Select(seed => generator.Generate(recipes.Recipe("line")!, raiders, 2, new SeededRandom(seed))).ToList();

        forces.Should().OnlyContain(f => f != null).And.OnlyContain(f => f!.Start.SelectMany(s => s.Groups).All(g => tier1.Contains(g)));
    }

    [Test]
    public void Generate_LeavesAStartTheBandsUnitCapDoesNotBindAsWithoutIt()
    {
        ContractForce Force(string band, int seed)
        {
            var recipes = ForceRecipeFile.Parse(ForceRecipeFixtures.Json.Replace("{ \"max\": 2, \"ceiling\": 2,", band), Contracts.ContractFixtures.Parse().Content!).Content!;
            return new ForceGenerator(recipes).Generate(recipes.Recipe("garrison")!, Faction("industrial"), 2, new SeededRandom(seed))!;
        }

        var unbound = Enumerable.Range(0, 200).Select(seed => (Seed: seed, Force: Force("{ \"max\": 2, \"ceiling\": 2,", seed)))
            .Where(f => f.Force.Origin!.StartUnits <= 6).ToList();

        unbound.Should().NotBeEmpty();
        foreach (var (seed, uncapped) in unbound)
            Force("{ \"max\": 2, \"ceiling\": 2, \"maxStartUnits\": 6,", seed).Should().BeEquivalentTo(uncapped);
    }

    [Test]
    public void Generate_SpendsTheThreatTheVariantCeilingLeavesOnCostlierUnitsBelowIt()
    {
        var json = ForceRecipeFixtures.With(ForceRecipeFixtures.Json.Replace("{ \"max\": 2, \"ceiling\": 2, \"mix\": { \"1\": 80, \"2\": 20 } }",
            "{ \"max\": 2, \"ceiling\": 2, \"mix\": { \"1\": 1, \"2\": 99 }, \"variantCeiling\": 1 }"), """
                { "id": "line", "label": "Line", "missionTypes": [], "start": [ { "pattern": "patrol", "share": 1.0, "maxCopies": 1 } ] },
            """);
        var recipes = ForceRecipeFile.Parse(json, Contracts.ContractFixtures.Parse().Content!).Content!;
        var generator = new ForceGenerator(recipes);
        var raiders = FactionFixtures.HumanFactions().Single(f => f.Id == "raiders");
        var groups = raiders.Units.ToDictionary(u => u.Id, u => u.Group);

        var forces = Enumerable.Range(0, 50).Select(seed => generator.Generate(recipes.Recipe("line")!, raiders, 1, new SeededRandom(seed))).ToList();

        forces.Should().OnlyContain(f => f != null);
        forces.Select(f => string.Join(",", f!.Start.Single().Groups)).Distinct().Should().Equal(string.Join(",", groups["badger"], groups["badger"], groups["scout-car"]));
    }

    [TestCase(false, 1)]
    [TestCase(true, 2)]
    public void Generate_FieldsAHumanFactionUpToTheVariantCeilingButTheTiersANamedRecipeAsks(bool named, int highest)
    {
        var json = ForceRecipeFixtures.With(ForceRecipeFixtures.Json.Replace("{ \"max\": 2, \"ceiling\": 2,", "{ \"max\": 2, \"ceiling\": 2, \"variantCeiling\": 1,"), """
                { "id": "leader", "label": "Leader", "missionTypes": [], "start": [ { "pattern": "heavy", "share": 0.4, "maxCopies": 1 }, { "pattern": "patrol", "share": 0.6 } ] },
            """);
        var recipes = ForceRecipeFile.Parse(json, Contracts.ContractFixtures.Parse().Content!).Content!;
        var generator = new ForceGenerator(recipes);
        var raiders = FactionFixtures.HumanFactions().Single(f => f.Id == "raiders");
        int Highest(ContractForce force) =>
            force.Start.Concat(force.Reinforcements.Select(r => r.Spawn)).SelectMany(s => s.Groups).Max(g => raiders.Units.Single(u => u.Group == g).Tier);

        var forces = Enumerable.Range(0, 100).Select(seed => generator.Generate(recipes.Recipe("leader")!, raiders, 1, new SeededRandom(seed), named)).ToList();

        forces.Should().OnlyContain(f => f != null);
        forces.Select(f => Highest(f!)).Distinct().Should().Equal(highest);
    }

    [Test]
    public void Generate_SettlesConditionalReinforcementsAtGeneration()
    {
        var forces = Garrisons("industrial").ToList();

        System.Func<ContractForce, bool> Heavy = force => force.Reinforcements.Any(r => r.Spawn.Squad == "heavy");
        System.Func<ContractForce, bool> Boss = force => force.Reinforcements.Any(r => r.Spawn.Squad == "boss");
        forces.Where(f => f.Difficulty < 4).Should().NotContain(f => Heavy(f.Force!));
        forces.Where(f => f.Difficulty >= 4).Select(f => Heavy(f.Force!)).Distinct().Should().BeEquivalentTo([true, false]);
        forces.SelectMany(f => f.Force!.Reinforcements).Where(r => r.Spawn.Squad == "heavy").Should().OnlyContain(r => r.Spawn.Count == 1);
        forces.Where(f => f.Force!.Reinforcements.Any(r => r.Spawn.Squad == "boss")).Select(f => f.Difficulty).Distinct().Should().BeEquivalentTo([8, 9, 10]);
        forces.Where(f => Boss(f.Force!)).Should().OnlyContain(f => f.Force!.Reinforcements.Single(r => r.Spawn.Squad == "boss").Spawn.Count == 1);
    }

    [Test]
    public void Generate_PicksAPatternOnlyFromItsLowestDifficulty()
    {
        const string guards = "{ \"pattern\": \"patrol\", \"share\": 0.6 }";
        var gated = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json
            .Replace("\"id\": \"heavy\",", "\"id\": \"heavy\", \"minDifficulty\": 4,")
            .Replace(guards, guards.Replace("\"patrol\"", "[\"patrol\", \"heavy\"]"))).Content!;
        var generator = new ForceGenerator(gated);

        foreach (var difficulty in Enumerable.Range(1, 10))
        {
            var forces = Enumerable.Range(0, 100).Select(seed => generator.Generate(gated.Recipe("garrison")!, Faction("industrial"), difficulty, new SeededRandom(seed))).ToList();

            forces.Any(f => f!.Start[0].Squad == "heavy").Should().Be(difficulty >= 4, $"difficulty {difficulty}");
            if (difficulty < 4)
                forces.Should().BeEquivalentTo(Enumerable.Range(0, 100).Select(seed =>
                    Generator.Generate(Recipes.Recipe("garrison")!, Faction("industrial"), difficulty, new SeededRandom(seed))), o => o.WithStrictOrdering());
        }
    }

    [Test]
    public void Generate_FillsASlotFromItsLowestDifficulty()
    {
        const string patrol = "\"id\": \"patrol\", \"slots\": [ { \"role\": \"line\" }, ";
        var recipes = ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHit.Replace(patrol,
            patrol + "{ \"role\": \"line\", \"tier\": \"low\", \"minDifficulty\": 5 }, ")).Content!;
        recipes.Pattern("patrol")!.Slots.Should().HaveCount(4);
        var generator = new ForceGenerator(recipes);

        int Units(int difficulty) => generator.Generate(recipes.Recipe("hit")!, Faction("industrial"), difficulty, new SeededRandom(1))!.Start[0].Groups.Count;

        Enumerable.Range(1, 4).Select(Units).Should().OnlyContain(units => units <= 3);
        Enumerable.Range(5, 6).Select(Units).Should().OnlyContain(units => units >= 3);
    }

    [Test]
    public void Generate_TagsTheUnitsOfTaggedSpawns()
    {
        var recipes = ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHit).Content!;

        var force = new ForceGenerator(recipes).Generate(recipes.Recipe("hit")!, Faction("haven"), 3, new SeededRandom(1))!;

        force.Start.Select(s => (s.Tag, s.Target)).Should().Equal(("command", true), (null, false));
        force.Reinforcements.Single().Spawn.Tag.Should().Be("late");
        force.Fields("command").Should().BeTrue();
        force.Fields("boss").Should().BeFalse();
    }

    [Test]
    public void Generate_FillsAColumnWithOneUnitAndTagsItsSlots()
    {
        var recipes = ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithColumn).Content!;
        var generator = new ForceGenerator(recipes);
        var columns = (from difficulty in Enumerable.Range(1, 10)
            from seed in Enumerable.Range(0, 100)
            select (Difficulty: difficulty, Force: generator.Generate(recipes.Recipe("column")!, Faction("industrial"), difficulty, new SeededRandom(seed)))).ToList();

        columns.Should().OnlyContain(c => c.Force != null);
        foreach (var (difficulty, force) in columns)
        {
            var column = force!.Start[0];
            column.Should().BeEquivalentTo(new { Count = 1, Order = ForceOrder.Convoy, Speed = 1.5, Target = false, Tag = (string?)null });
            column.Groups.Distinct().Should().ContainSingle();
            column.GroupTags.Should().HaveCount(column.Groups.Count).And.StartWith(["marked", "plain", "marked"]);
            force.Start[1].GroupTags.Should().BeNull();
            force.Start.Select(s => (s.Column, s.OnContact)).Should().Equal(("freight", new ContactReaction(1.2, 1)), ("freight", new ContactReaction(Hunt: 0.5)));
            force.Counted("marked").Should().BeGreaterThanOrEqualTo(2);
            force.Counted("plain").Should().BeGreaterThanOrEqualTo(1);
            force.Start.Sum(s => s.Count * s.Groups.Sum(g => Faction("industrial").Units.Single(u => u.Group == g).Threat)).Should()
                .BeLessThanOrEqualTo(recipes.Budget.At(difficulty));
        }

        columns.Select(c => c.Force!.Start[0].Groups.Count).Distinct().Should().BeEquivalentTo([3, 4, 5]);
        columns.Select(c => c.Force!.Start[0].Groups[0]).Distinct().Should().HaveCountGreaterThan(2);
    }

    [TestCase(10, 3, true)]
    [TestCase(10, 2, false)]
    [TestCase(17, null, false)]
    public void Generate_GivesNoColumnWhenItsRequiredSlotsCantBeFilled(int threat, int? maxPerForce, bool fields)
    {
        var recipes = ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithColumn).Content!;
        var faction = Faction("industrial") with
        {
            Units =
            [
                new CatalogueUnit("hauler", "Hauler", 1, 1, ["line"], threat, MaxPerForce: maxPerForce),
                new CatalogueUnit("guard", "Guard", 1, 1, ["scout"], 5)
            ]
        };

        new ForceGenerator(recipes).CanField(recipes.Recipe("column")!, faction, 1).Should().Be(fields);
    }

    [Test]
    public void Generate_GivesTheSameForceForTheSameSeed()
    {
        var recipe = Recipes.Recipe("garrison")!;

        Generator.Generate(recipe, Faction("industrial"), 6, new SeededRandom(7)).Should()
            .BeEquivalentTo(Generator.Generate(recipe, Faction("industrial"), 6, new SeededRandom(7)), o => o.WithStrictOrdering());
    }

    [Test]
    public void Generate_FieldsATaggedSquadWhereTheFactionHasOneWithinTheBudget()
    {
        var duel = Recipes.Recipe("duel")!;

        var force = Generator.Generate(duel, Faction("industrial"), 5, new SeededRandom(1))!;

        force.Start.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Squad = "duel-pair", Groups = new[] { "Industrial_Attack_Slagger", "Industrial_Defense_Bastion", "Industrial_Defense_Lifter" }, Count = 1,
            Order = ForceOrder.Hunt
        });
        Generator.Generate(duel, Faction("industrial"), 4, new SeededRandom(1)).Should().BeNull();
        Generator.CanField(duel, Faction("industrial"), 4).Should().BeFalse();
        Generator.CanField(duel, Faction("haven"), 10).Should().BeFalse();
    }

    [TestCase("duel-1", 1)]
    [TestCase("duel-2", 2)]
    [TestCase("duel-4", 4)]
    public void Generate_FieldsExactlyTheDuelSizeAtEveryDifficultyForHiveAndHumanFactions(string id, int size)
    {
        var recipe = Recipes.Recipe(id)!;
        var factions = new[] { Faction("industrial"), Faction("haven"), FactionFixtures.HumanFactions().Single(f => f.Id == "raiders") };

        var forces = (from faction in factions
            from difficulty in Enumerable.Range(1, 10)
            from seed in Enumerable.Range(0, 40)
            select (Faction: faction, Difficulty: difficulty, Force: Generator.Generate(recipe, faction, difficulty, new SeededRandom(seed)))).ToList();

        forces.Should().OnlyContain(f => f.Force != null);
        foreach (var (faction, difficulty, force) in forces)
        {
            var units = faction.Units.ToDictionary(u => u.Group);
            force!.Faction.Should().Be(faction.Id);
            force.Reinforcements.Should().BeEmpty();
            force.Ambient.Should().BeFalse();
            force.Start.Sum(s => s.Count * s.Groups.Sum(g => units[g].Units)).Should().Be(size);
            force.Start.Should().OnlyContain(s => s.Order == ForceOrder.Hunt && s.Target && s.Respawn == null);
            force.Origin!.StartUnits.Should().Be(size);
            force.Origin.StartThreat.Should().BeLessThanOrEqualTo(Recipes.Budget.At(difficulty));
        }
    }

    [Test]
    public void Generate_GivesNoDuelForceWhenTheCatalogueCantFieldItsSizeInSingleUnits()
    {
        var swarmOnly = Faction("industrial") with { Units = [new CatalogueUnit("workhands", "Industrial_Defense_Workhand_Small", 3, 1, ["line"], 24)] };
        var oneOfAKind = Faction("industrial") with { Units = [new CatalogueUnit("lifter", "Industrial_Defense_Lifter", 1, 1, ["line"], 6, MaxPerForce: 1)] };

        Generator.CanField(Recipes.Recipe("duel-1")!, swarmOnly, 3).Should().BeFalse();
        Generator.CanField(Recipes.Recipe("duel-1")!, oneOfAKind, 3).Should().BeTrue();
        Generator.CanField(Recipes.Recipe("duel-2")!, oneOfAKind, 3).Should().BeFalse();
        Generator.Generate(Recipes.Recipe("duel-4")!, oneOfAKind, 3, new SeededRandom(1)).Should().BeNull();
    }

    [Test]
    public void Generate_GivesNoForceWhenTheCatalogueCantFieldTheMinimum()
    {
        var weak = Faction("haven") with { Units = [new CatalogueUnit("captain", "Haven_Defense_Enforcer", 1, 1, ["line"], 30)] };
        var garrison = Recipes.Recipe("garrison")!;

        Generator.CanField(garrison, weak, 1).Should().BeFalse();
        Generator.Generate(garrison, weak, 1, new SeededRandom(3)).Should().BeNull();
        Generator.CanField(garrison, weak, 5).Should().BeTrue();
    }

    [Test]
    public void Generate_KeepsEveryFiringWithinTheUnitCapAndFieldsTheRecipesOwnReinforcement()
    {
        var crowd = Faction("industrial") with
        {
            Units =
            [
                new CatalogueUnit("crowd", "Industrial_Attack_SnapMite_Medium", 9, 1, ["line"], 10),
                new CatalogueUnit("lifter", "Industrial_Defense_Lifter", 1, 1, ["line"], 6)
            ]
        };
        var endless = Recipes.Recipe("endless-waves")!;

        var forces = Enumerable.Range(0, 200).Select(seed => Generator.Generate(endless, crowd, 2, new SeededRandom(seed))).ToList();

        forces.Should().OnlyContain(f => f != null && f.Reinforcements.Count == 1 && !f.IsFinite);
        forces.Select(f => f!.Reinforcements[0].Spawn).Should().OnlyContain(s => s.Count * s.Groups.Sum(g => g == "Industrial_Defense_Lifter" ? 1 : 9) <= 10);
    }

    [Test]
    public void Generate_ScalesTheStartAndTheFiringsByTheFactionsForceSize()
    {
        var recipes = ForceRecipeFile.Parse(ForceRecipeFixtures.Json.Replace("{ \"max\": 2, \"ceiling\": 2,", "{ \"max\": 2, \"ceiling\": 2, \"maxStartUnits\": 4,"),
            Contracts.ContractFixtures.Parse().Content!).Content!;
        var generator = new ForceGenerator(recipes);
        var twice = Faction("industrial") with { ForceSize = 2 };
        var units = twice.Units.ToDictionary(u => u.Group, u => u.Units);
        List<ContractForce> Forces(string recipe, Faction faction) =>
            Enumerable.Range(0, 100).Select(seed => generator.Generate(recipes.Recipe(recipe)!, faction, 2, new SeededRandom(seed))!).ToList();
        int Firing(ContractForce force) => force.Reinforcements.Max(r => r.Spawn.Count * r.Spawn.Groups.Sum(g => units[g]));

        var starts = Forces("garrison", twice).Select(f => f.Origin!).ToList();
        starts.Should().OnlyContain(o => o.StartUnits <= 8 && o.StartThreat <= 2 * recipes.Budget.At(2)).And.Contain(o => o.StartUnits > 4);
        starts.Average(o => o.StartThreat).Should().BeGreaterThan(1.5 * Forces("garrison", Faction("industrial")).Average(f => f.Origin!.StartThreat));
        Forces("endless-waves", twice).Average(Firing).Should().BeGreaterThan(Forces("endless-waves", Faction("industrial")).Average(Firing));
    }

    [Test]
    public void Generate_KeepsAForceOfAnExactSizeWhateverTheFactionsForceSize()
    {
        var recipe = Recipes.Recipe("duel-2")!;
        // Units dear enough that the budget decides which duels can be fielded.
        var dear = Faction("industrial") with { Units = Faction("industrial").Units.Select(u => u with { Threat = u.Threat * 3 }).ToList() };
        int Fielded(ByDifficulty size) =>
            Enumerable.Range(0, 100).Count(seed => Generator.Generate(recipe, dear with { ForceSize = size }, 1, new SeededRandom(seed)) != null);

        Fielded(3).Should().Be(Fielded(1));
        Fielded(0.5).Should().Be(Fielded(1));
    }

    [Test]
    public void Generate_GivesNoForceWhenTheRecipesOwnReinforcementCantBeFilled()
    {
        var endless = Recipes.Recipe("endless-waves")!;
        var noWave = endless with
        {
            Reinforcements = [endless.Reinforcements[0] with { Spawn = endless.Reinforcements[0].Spawn with { Share = 0.05 } }]
        };

        Generator.Generate(noWave, Faction("industrial"), 1, new SeededRandom(1)).Should().BeNull();
        Generator.CanField(noWave, Faction("industrial"), 1).Should().BeFalse();
        Generator.CanField(endless, Faction("industrial"), 1).Should().BeTrue();
    }
}
