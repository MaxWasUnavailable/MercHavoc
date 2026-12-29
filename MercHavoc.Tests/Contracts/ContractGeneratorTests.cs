using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Forces;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Text;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Forces;
using MercHavoc.Tests.Reputations;
using MercHavoc.Tests.Worlds;

namespace MercHavoc.Tests.Contracts;

public class ContractGeneratorTests
{
    private static readonly ContractContent Content = ContractFixtures.Content();
    private static readonly string WithGatewayFrom4 = ContractFixtures.Json.Replace("\"min\": 2, \"max\": 5", "\"min\": 4, \"max\": 5");

    [Test]
    public void Generate_IsDeterministicPerSeed()
    {
        var generator = new ContractGenerator(Content, Content.Templates);

        generator.Generate(42, 4).Should().BeEquivalentTo(generator.Generate(42, 4), o => o.WithStrictOrdering());
        generator.Generate(42, 4).Should().NotBeEquivalentTo(generator.Generate(43, 4));
    }

    [Test]
    public void GenerateBoard_FillsTheBoardFromTheTemplatesThatAreLeft()
    {
        var partial = Content.Without([new TemplateProblem(Content.Template("gateway-raid")!, "broken")]);

        new ContractGenerator(partial, partial.Templates).GenerateBoard(7, 4, ReputationFixtures.Reputation(20)).Select(c => c.TemplateId)
            .Should().HaveCount(4).And.OnlyContain(id => id == "town-sweep");
    }

    [Test]
    public void Generate_PicksAWordPerVarByTheContractIdAndFillsTheLabels()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithBriefing).Content!;
        var template = content.Template("town-drop")!;
        var generator = new ContractGenerator(content, [template]);

        var contracts = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        foreach (var (var, words) in template.Vars)
            contracts.Select(c => c.Vars[var]).Distinct().Should().BeEquivalentTo(words);
        contracts.Select(c => (c.Vars["goods"], c.Vars["clerk"])).Distinct().Should().HaveCount(9, "each var is picked on its own");
        contracts.Should().OnlyContain(c => c.Objectives[0].Label == $"Find the {LabelCase.Of(c.Vars["goods"])}" &&
                                            c.Objectives[0].Spec!.DeliverLabel == $"Take the {LabelCase.Of(c.Vars["goods"])} to the North Gate");
        generator.Generate(7, 4).Should().BeEquivalentTo(generator.Generate(7, 4));
    }

    [Test]
    public void Generate_FillsTheNoticesOfTheForce()
    {
        var contracts = ContractFixtures.Parse(ContractFixtures.WithRaiders, FactionFixtures.HumanFactions()).Content!;
        var recipes = ForceRecipeFile.Parse(ForceRecipeFixtures.WithHostility
            .Replace("Reinforcements inbound.", "{target} {target:has|have} sent for help at {map}."), contracts).Content!;
        var generator = new ContractGenerator(contracts, [contracts.Template("raider-sweep")!], recipes: recipes);

        var notices = generator.Generate(1, 40, ReputationFixtures.Reputation(standings: ("raiders", -5)))
            .Where(c => c.TargetId == "raiders").Select(c => c.Force!.Reinforcements.Last().Notice).Distinct();

        notices.Should().Equal("Scrap raiders have sent for help at Small Town.");
    }

    [Test]
    public void Generate_FollowsTheTemplatesAndEmployers()
    {
        var generator = new ContractGenerator(Content, Content.Templates);

        var contracts = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        contracts.Select(c => c.Id).Should().OnlyHaveUniqueItems();
        foreach (var contract in contracts)
        {
            var template = Content.Template(contract.TemplateId)!;
            var employer = Content.Employer(contract.EmployerId)!;
            template.Employers.Should().Contain(contract.EmployerId);
            employer.IsHostileTo(contract.TargetId).Should().BeTrue();
            template.Targets.Should().Contain(contract.TargetId);
            contract.Objectives.Count.Should().BeInRange(2, 3);
            contract.Objectives.Should().Contain(o => o.Required);
            var templateIds = template.Objectives.Select(o => o.Id).ToList();
            contract.Objectives.Select(o => templateIds.IndexOf(o.Id)).Should().NotContain(-1).And.BeInAscendingOrder();
            contract.Difficulty.Should().BeInRange(template.Difficulty.Min, template.Difficulty.Max);
            contract.Days.Should().Be(template.Days);
            contract.SalvageSharePercent.Should().BeInRange(10, 30);
            contract.Enemies.EnemyType.Should().Be(contract.TargetId == "haven" ? "EnemyTypeData_Haven" : null);
            if (template.TimeLimitMinutes is { } limit)
                contract.TimeLimitSeconds.Should().BeInRange(limit.Min * 60, limit.Max * 60);
            else
                contract.TimeLimitSeconds.Should().BeNull();
        }

        contracts.Select(c => c.EmployerId).Distinct().Should().HaveCount(2);
        contracts.Select(c => c.Objectives.Count).Distinct().Should().HaveCount(2);
    }

    [Test]
    public void Generate_KeepsTheBoardsOfTemplatesWithoutKinds()
    {
        var generator = new ContractGenerator(Content, Content.Templates);

        var board = generator.Generate(7, 4)
            .Select(c => $"{c.TemplateId} {c.EmployerId} {c.TargetId} {c.Difficulty} {string.Join("+", c.Objectives.Select(o => o.Id))} {c.Pay}");

        board.Should().Equal(
            "town-sweep militia industrial 2 Obj_Elimination+Obj_Cargo 4000",
            "town-sweep militia industrial 1 Obj_Elimination+Obj_Cargo 3000",
            "town-sweep militia industrial 1 Obj_Elimination+Obj_Cargo 3000",
            "gateway-raid broker haven 5 Obj_Radar+Obj_SAM+Obj_Turrets 13500");
    }

    [Test]
    public void Generate_TurnsTheMapOfHalfTheContractsButNotOfTemplatesKeptAsMade()
    {
        var content = ContractFixtures.Parse(ContractFixtures.Json.Replace("\"basePay\": 2000", "\"basePay\": 2000, \"asMade\": \"one way in\"")).Content!;

        var contracts = Enumerable.Range(0, 100).SelectMany(seed => new ContractGenerator(content, content.Templates).Generate(seed, 4)).ToList();

        contracts.Where(c => c.TemplateId == "town-sweep").Should().OnlyContain(c => !c.Turned);
        var gateway = contracts.Where(c => c.TemplateId == "gateway-raid").ToList();
        gateway.Count(c => c.Turned).Should().BeInRange(gateway.Count * 4 / 10, gateway.Count * 6 / 10);
    }

    [Test]
    public void Generate_KeepsItsTemplatesLayout()
    {
        var content = ContractFixtures.Parse(ContractFixtures.OnLayout).Content!;

        var contract = new ContractGenerator(content, [content.Template("quarry-hold")!]).Generate(1, 1)[0];

        contract.Should().BeEquivalentTo(new { Layout = "quarry", Map = "Quarry" });
    }

    [Test]
    public void Generate_AlwaysIncludesTheObjectivesTheGameModeAdds()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithObjectiveKinds).Content!;
        var generator = new ContractGenerator(content, [content.Template("hold-the-town")!]);

        var contracts = Enumerable.Range(0, 20).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        contracts.Should().AllSatisfy(c => c.Objectives.Where(o => o.Spec != null).Should().BeEquivalentTo(new[]
        {
            new ContractObjective("hold", "Hold out", true, ObjectiveSpec.Survive(180)),
            new ContractObjective("relay", "Reach the relay", false, ObjectiveSpec.Reach(new ForcePlacement(ForcePlacementKind.Sector, "North"), 40))
        }));
        contracts.Select(c => c.Objectives.Count).Distinct().Should().BeEquivalentTo([2, 3]);
    }

    [Test]
    public void Generate_FieldsAForceOfTheTargetsFactionWhereTheTemplateListsOne()
    {
        var generator = new ContractGenerator(Content, Content.Templates, ForceFixtures.Content());

        var contracts = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        generator.Generate(42, 4).Should().BeEquivalentTo(generator.Generate(42, 4), o => o.WithStrictOrdering());
        contracts.Where(c => c.TemplateId == "town-sweep").Should().OnlyContain(c => c.Force == null);
        var raids = contracts.Where(c => c.TemplateId == "gateway-raid").ToList();
        raids.Where(c => c.TargetId == "haven").Should().NotBeEmpty().And.OnlyContain(c => c.Force!.Id == "haven-garrison");
        raids.Where(c => c.TargetId == "industrial").Select(c => c.Force!.Id).Distinct().Should().BeEquivalentTo("industrial-waves", "industrial-patrol");
    }

    [Test]
    public void Generate_LeavesTheRestOfTheBoardAsWithoutForces()
    {
        var withForces = new ContractGenerator(Content, Content.Templates, ForceFixtures.Content()).Generate(7, 4);
        var without = new ContractGenerator(Content, Content.Templates).Generate(7, 4);

        without.Should().OnlyContain(c => c.Force == null);
        withForces.Select(c => c with { Force = null }).Should().BeEquivalentTo(without, o => o.WithStrictOrdering());
    }

    [Test]
    public void Generate_ScalesPayAndEnemiesWithDifficultyAndEmployer()
    {
        var generator = new ContractGenerator(Content, Content.Templates);

        var contracts = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        // Gateway raid: (4000 base + 1000 per difficulty) x the employer's 1.0 or 1.5, rounded to 50.
        var militia = contracts.First(c => c is { TemplateId: "gateway-raid", EmployerId: "militia", Difficulty: 3 });
        militia.Should().BeEquivalentTo(new { Pay = 7000, BonusPerObjective = 500 });
        militia.Enemies.Should().BeEquivalentTo(new { SpawnModifier = 1.2, PointLimitModifier = 1.1 });
        contracts.First(c => c is { TemplateId: "gateway-raid", EmployerId: "broker", Difficulty: 3 })
            .Should().BeEquivalentTo(new { Pay = 10500, BonusPerObjective = 750 });
    }

    [Test]
    public void Generate_CarriesTheTemplatesSquadCapAndType()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithDestroy).Content!;

        var contracts = new ContractGenerator(content, content.Templates).Generate(7, 12);

        contracts.Should().OnlyContain(c => c.MaxSquadmates == content.Template(c.TemplateId)!.MaxSquadmates)
            .And.Contain(c => c.MaxSquadmates == 1);
        contracts.Should().OnlyContain(c => c.Type == content.Template(c.TemplateId)!.Type)
            .And.Contain(c => c.Type == "assassination").And.Contain(c => c.Type == "strike");
    }

    [Test]
    public void Generate_GeneratesTheForceFromTheTypesRecipesWhereNoHandWrittenForceFits()
    {
        var generator = new ContractGenerator(Content, Content.Templates, ForceFixtures.Content(), ForceRecipeFixtures.Content());

        var contracts = Enumerable.Range(0, 100).SelectMany(seed => generator.Generate(seed, 4)).ToList();
        System.Func<double, int> Round = pay => (int)System.Math.Round(pay / 50, System.MidpointRounding.AwayFromZero) * 50;

        contracts.Where(c => c.TemplateId == "gateway-raid").Should().OnlyContain(c => c.Force != null && c.Force.Origin == null);
        var sweeps = contracts.Where(c => c.TemplateId == "town-sweep").ToList();
        sweeps.Should().OnlyContain(c => c.Force!.Faction == c.TargetId && c.Force.Origin != null);
        sweeps.Select(c => c.Force!.Origin!.Recipe).Distinct().Should().BeEquivalentTo("garrison", "endless-waves");
        sweeps.Where(c => c.Force!.Origin!.Recipe == "endless-waves").Should().OnlyContain(c => c.Pay == Round((2000 + 1000 * c.Difficulty) * 1.5));
        sweeps.Where(c => c.Force!.Origin!.Recipe == "garrison").Should().OnlyContain(c => c.Pay == 2000 + 1000 * c.Difficulty);
        generator.Generate(42, 4).Should().BeEquivalentTo(generator.Generate(42, 4), o => o.WithStrictOrdering());
    }

    [Test]
    public void Generate_WeighsTheTypesRecipesByTheTargetsFactors()
    {
        int EndlessWaves(string factors) => Sweeps(factors).Count(recipe => recipe == "endless-waves");

        EndlessWaves("{}").Should().BeInRange(60, 140);
        EndlessWaves("{ \"endless-waves\": 6 }").Should().BeInRange(210, 320);
        EndlessWaves("{ \"endless-waves\": 0.2 }").Should().BeInRange(5, 50);
    }

    [TestCase("{ \"endless-waves\": 0 }", "garrison")]
    [TestCase("{ \"garrison\": 0 }", "endless-waves")]
    [TestCase("{ \"garrison\": 0, \"endless-waves\": 0 }", "garrison", "endless-waves")]
    public void Generate_LeavesOutARecipeWithAFactorOf0WhileTheTypeHasAnother(string factors, params string[] expected) =>
        Sweeps(factors).Distinct().Should().BeEquivalentTo(expected);

    [TestCase("{ \"endless-waves\": 0 }")]
    [TestCase("{ \"endless-waves\": 0, \"garrison\": 0 }")]
    [TestCase("{ \"endless-waves\": 5 }")]
    public void Generate_FieldsTheRecipeATemplateNamesWhateverTheTargetsFactors(string factors) =>
        Sweeps(factors, "endless-waves").Distinct().Should().Equal("endless-waves");

    [TestCase("endless-waves", "endless-waves")]
    [TestCase("none", null)]
    public void Generate_FollowsTheTemplatesRecipe(string recipe, string? expected)
    {
        var content = ContractFixtures.Parse(ContractFixtures.Json.Replace("\"map\": \"Small Town\", \"type\": \"strike\",",
            $"\"map\": \"Small Town\", \"type\": \"strike\", \"recipe\": \"{recipe}\",")).Content!;
        var generator = new ContractGenerator(content, [content.Template("town-sweep")!], recipes: ForceRecipeFixtures.Content());

        var contracts = Enumerable.Range(0, 20).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        contracts.Select(c => c.Force?.Origin?.Recipe).Distinct().Should().Equal(expected);
    }

    [Test]
    public void Generate_OffersNoTargetWhoseCatalogueCantFieldTheRecipes()
    {
        var factions = FactionFixtures.Factions(json => json.Replace(
            """{ "id": "constable", "group": "Haven_Defense_Constable", "tier": 1, "roles": ["line"], "threat": 9 },""", ""));
        var content = ContractFixtures.Parse(ContractFixtures.Json, factions).Content!;
        var generator = new ContractGenerator(content, content.Templates, recipes: ForceRecipeFixtures.Content());

        var contracts = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        generator.Withheld.Should().Equal(new WithheldTarget("gateway-raid", "haven"));
        contracts.Should().OnlyContain(c => c.TargetId == "industrial" && c.EmployerId == "militia" && c.Force != null);
    }

    [Test]
    public void Generate_PostsContractsAgainstAHumanFactionThatItsVariantsFieldWithoutTheMapsSpawning()
    {
        var file = ContractFixtures.Parse(ContractFixtures.WithRaiders, FactionFixtures.HumanFactions());
        file.Errors.Should().BeEmpty();
        var content = file.Content!;
        var generator = new ContractGenerator(content, [content.Template("raider-sweep")!], recipes: ForceRecipeFile.Parse(ForceRecipeFixtures.WithAmbush, content).Content);

        var contracts = Enumerable.Range(0, 100).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        generator.Withheld.Should().BeEmpty();
        var raids = contracts.Where(c => c.TargetId == "raiders").ToList();
        raids.Should().NotBeEmpty().And.OnlyContain(c => c.EmployerId == "militia" && c.Force != null && !c.Force.Ambient && c.Enemies.EnemyType == null);
        raids.SelectMany(c => c.Force!.Start.Concat(c.Force.Reinforcements.Select(r => r.Spawn))).SelectMany(s => s.Groups)
            .Should().OnlyContain(g => ForceUnit.Variant(g) != null);
        contracts.Where(c => c.TargetId == "industrial").Should().Contain(c => c.Force!.Ambient);
    }

    [Test]
    public void Generate_WithholdsAHumanTargetWhoseSpawnableVariantsCantFillItsRecipes()
    {
        var parsed = ContractFixtures.Parse(ContractFixtures.WithRaiders, FactionFile.Parse(FactionFixtures.HumanFiles(), FactionFixtures.Variants).Factions!).Content!;
        var content = parsed.Fielding(id => id == "scout-car-h2", FactionFixtures.PriceOf(FactionFixtures.Prices), [], out var notes);

        var generator = new ContractGenerator(content, [content.Template("raider-sweep")!], recipes: ForceRecipeFixtures.Content());

        content.Faction("raiders")!.Units.Select(u => u.Id).Should().Equal("scout-car");
        notes.Should().HaveCount(5);
        generator.Withheld.Should().Equal(new WithheldTarget("raider-sweep", "raiders"));
        Enumerable.Range(0, 20).SelectMany(seed => generator.Generate(seed, 4)).Should().OnlyContain(c => c.TargetId == "industrial");
    }

    [Test]
    public void Generate_OffersNoHandWrittenForceWhoseVariantsCantBeSpawned()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithRaiders
                .Replace("[\"haven-garrison\", \"industrial-waves\", \"industrial-patrol\"]", "[]")
                .Replace("\"id\": \"raider-sweep\",", "\"id\": \"raider-sweep\", \"forces\": [\"raid\", \"ambush\"],"),
            FactionFixtures.HumanFactions()).Content!;
        var forces = ForceFile.Parse("""
            {
              "schemaVersion": 1,
              "squads": [
                { "id": "technicals", "faction": "raiders", "groups": ["variant:technical-b1"] },
                { "id": "badgers", "faction": "raiders", "groups": ["variant:technical-b1", "variant:badger-g2"] }
              ],
              "forces": [
                { "id": "raid", "start": [ { "squad": "technicals" } ] },
                { "id": "ambush", "start": [ { "squad": "technicals" } ], "reinforcements": [ { "squad": "badgers", "when": { "afterSeconds": 60 } } ] }
              ]
            }
            """, content, FactionFixtures.Variants).Content!;

        ContractGenerator Generator(Func<string, bool> spawnable, out IReadOnlyList<string> notes) =>
            new(content, [content.Template("raider-sweep")!], forces.Fielding(spawnable, out notes), ForceRecipeFixtures.Content());
        IEnumerable<string> Raids(ContractGenerator generator) =>
            Enumerable.Range(0, 30).SelectMany(seed => generator.Generate(seed, 4)).Where(c => c.TargetId == "raiders").Select(c => c.Force!.Id).Distinct();

        var all = Generator(_ => true, out var none);
        var withoutBadgers = Generator(id => id != "badger-g2", out var one);
        var withoutAny = Generator(_ => false, out var both);

        none.Should().BeEmpty();
        Raids(all).Should().BeEquivalentTo("raid", "ambush");
        one.Should().Equal("Force 'ambush' is left out: its variant 'badger-g2' can't be spawned");
        withoutBadgers.Withheld.Should().BeEmpty();
        Raids(withoutBadgers).Should().Equal("raid");
        both.Should().HaveCount(2);
        withoutAny.Withheld.Should().Equal(new WithheldTarget("raider-sweep", "raiders"));
        Raids(withoutAny).Should().BeEmpty();
    }

    [Test]
    public void Generate_PostsDuelsAgainstHiveAndHumanTargetsWithExactlyTheirOpponents()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithDuels.Replace("[\"industrial\", \"haven\"]", "[\"industrial\", \"raiders\"]"),
            FactionFixtures.HumanFactions()).Content!;
        var generator = new ContractGenerator(content, content.Templates.Where(t => t.Type == "duel").ToList(), recipes: ForceRecipeFile.Parse(ForceRecipeFixtures.Json, content).Content!);

        var duels = Enumerable.Range(0, 100).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        generator.Withheld.Should().BeEmpty();
        duels.Select(c => c.TemplateId).Distinct().Should().BeEquivalentTo("arena-1v1", "arena-2v2");
        duels.Select(c => c.TargetId).Distinct().Should().BeEquivalentTo("industrial", "raiders");
        duels.Should().OnlyContain(c => c.Type == "duel" && c.Force != null && !c.Force.Ambient && c.Force.Reinforcements.Count == 0
                                         && c.Force.Origin!.StartUnits == c.MaxSquadmates + 1);
        duels.Where(c => c.TargetId == "raiders").Should().OnlyContain(c => c.Force!.GroupNames.Count == 0 || c.Force.Start.All(s => s.Groups.All(g => ForceUnit.Variant(g) != null)));
    }

    [Test]
    public void Generate_WithholdsADuelFromATargetThatCantFieldItsSize()
    {
        var parsed = ContractFixtures.Parse(ContractFixtures.WithDuels).Content!;
        var crowds = new CatalogueUnit("workhands", "Industrial_Defense_Workhand_Small", 3, 1, ["line"], 24);
        var content = new ContractContent(parsed.Board, parsed.Pay, parsed.Enemies,
            parsed.Factions.Select(f => f.Id == "haven" ? f with { Units = [crowds] } : f).ToList(), parsed.Templates);

        var generator = new ContractGenerator(content, content.Templates.Where(t => t.Id == "arena-1v1").ToList(), recipes: ForceRecipeFixtures.Parse(contracts: ContractFixtures.WithDuels).Content!);

        generator.Withheld.Should().Equal(new WithheldTarget("arena-1v1", "haven"));
        Enumerable.Range(0, 30).SelectMany(seed => generator.Generate(seed, 4)).Should().OnlyContain(c => c.TargetId == "industrial");
    }

    [Test]
    public void Generate_WithholdsAHumanTargetFromATemplateThatKeepsTheMapsSpawning()
    {
        var json = ContractFixtures.WithRaiders.Replace("\"id\": \"raider-sweep\",", "\"id\": \"raider-sweep\", \"recipe\": \"none\",");
        var content = ContractFixtures.Parse(json, FactionFixtures.HumanFactions()).Content!;

        var generator = new ContractGenerator(content, [content.Template("raider-sweep")!], recipes: ForceRecipeFixtures.Content());

        content.Template("raider-sweep")!.Recipe.Should().Be("none");
        generator.Withheld.Should().Equal(new WithheldTarget("raider-sweep", "raiders"));
    }

    [Test]
    public void Generate_WithAReputation_DrawsTheSameContractsWithItsPayAndStakes()
    {
        var generator = new ContractGenerator(Content, Content.Templates);
        var reputation = ReputationFixtures.Reputation(standings: ("militia", -10));

        var contracts = generator.Generate(42, 30, reputation);

        var plain = generator.Generate(42, 30);
        contracts.Select(c => c with { Pay = 0, BonusPerObjective = 0, Stakes = ContractStakes.None })
            .Should().BeEquivalentTo(plain.Select(c => c with { Pay = 0, BonusPerObjective = 0 }), o => o.WithStrictOrdering());
        contracts.Should().OnlyContain(c => c.Stakes == reputation.StakesOf(c, false)).And.Contain(c => c.Difficulty > reputation.Ceiling);
        contracts.Zip(plain).Where(pair => pair.First.EmployerId == "militia").Should().NotBeEmpty()
            .And.OnlyContain(pair => pair.First.Pay == pair.Second.Pay / 2 && pair.First.BonusPerObjective == pair.Second.BonusPerObjective / 2);
        contracts.Zip(plain).Where(pair => pair.First.EmployerId == "broker").Should().NotBeEmpty()
            .And.OnlyContain(pair => pair.First.Pay == pair.Second.Pay && pair.First.BonusPerObjective == pair.Second.BonusPerObjective);
    }

    // The fixture bands' hostility: none from -4, reinforcements from -7, a kill squad below.
    [TestCase(-4, Hostility.None, new string[0])]
    [TestCase(-5, Hostility.Reinforcements, new[] { "patrol" })]
    [TestCase(-7, Hostility.Reinforcements, new[] { "patrol" })]
    [TestCase(-8, Hostility.KillSquad, new[] { "patrol", "heavy" })]
    public void Generate_AddsTheHostilitySpawnsOfTheTargetsStandingToTheForce(int standing, Hostility hostility, string[] squads)
    {
        var (content, recipes) = Hostile(ContractFixtures.WithRaiders);
        var generator = new ContractGenerator(content, [content.Template("raider-sweep")!], recipes: recipes);

        var plain = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4)).ToList();
        var contracts = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4, ReputationFixtures.Reputation(standings: ("raiders", standing)))).ToList();

        contracts.Select(c => c.TargetId).Distinct().Should().BeEquivalentTo("raiders", "industrial");
        foreach (var (contract, before) in contracts.Zip(plain))
        {
            var force = contract.Force!;
            var own = before.Force!.Reinforcements.Count;
            var raiders = contract.TargetId == "raiders";
            force.Hostility.Should().Be(raiders ? hostility : Hostility.None);
            force.Reinforcements.Skip(own).Select(r => r.Spawn.Squad).Should().Equal(raiders ? squads : []);
            force.Reinforcements.Skip(own).Should().OnlyContain(r => r.Times == 1 && r.Spawn.Groups.All(g => ForceUnit.Variant(g) != null));
            (contract with { Stakes = before.Stakes, Force = force with { Reinforcements = force.Reinforcements.Take(own).ToList(), Hostility = Hostility.None } })
                .Should().BeEquivalentTo(before, o => o.WithStrictOrdering());
        }
    }

    [Test]
    public void Generate_AddsHostilitySpawnsToHandWrittenForcesAndNoneWithoutAForce()
    {
        var (content, recipes) = Hostile(ContractFixtures.WithRaiders
            .Replace("[\"haven-garrison\", \"industrial-waves\", \"industrial-patrol\"]", "[]")
            .Replace("\"id\": \"raider-sweep\",", "\"id\": \"raider-sweep\", \"forces\": [\"raid\"], \"recipe\": \"none\","));
        var forces = ForceFile.Parse("""
            {
              "schemaVersion": 1,
              "squads": [ { "id": "technicals", "faction": "raiders", "groups": ["variant:technical-b1"] } ],
              "forces": [ { "id": "raid", "start": [ { "squad": "technicals", "count": 3 } ] } ]
            }
            """, content).Content!;
        var generator = new ContractGenerator(content, [content.Template("raider-sweep")!], forces, recipes);

        var contracts = Enumerable.Range(0, 20).SelectMany(seed => generator.Generate(seed, 4, ReputationFixtures.Reputation(standings: ("raiders", -10)))).ToList();

        contracts.Where(c => c.TargetId == "raiders").Should().NotBeEmpty()
            .And.OnlyContain(c => c.Force!.Id == "raid" && c.Force.Reinforcements.Count == 2 && c.Force.Hostility == Hostility.KillSquad);
        contracts.Where(c => c.TargetId == "industrial").Should().NotBeEmpty().And.OnlyContain(c => c.Force == null);
    }

    [Test]
    public void Generate_AddsNoHostilitySpawnsToDuels()
    {
        var (content, recipes) = Hostile(ContractFixtures.WithDuels.Replace("[\"industrial\", \"haven\"]", "[\"industrial\", \"raiders\"]"));
        var generator = new ContractGenerator(content, content.Templates.Where(t => t.Type == "duel").ToList(), recipes: recipes);

        var duels = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4, ReputationFixtures.Reputation(standings: ("raiders", -10)))).ToList();

        duels.Select(c => c.TargetId).Should().Contain("raiders");
        duels.Should().OnlyContain(c => c.Force!.Reinforcements.Count == 0 && c.Force.Hostility == Hostility.None);
    }

    [Test]
    public void Generate_LeavesOutHostilitySpawnsTheCatalogueCantFill()
    {
        var (content, _) = Hostile(ContractFixtures.WithRaiders);
        var unaffordable = ForceRecipeFile.Parse(ForceRecipeFixtures.WithHostility.Replace("\"share\": 0.4, \"maxCopies\": 2", "\"share\": 0.01, \"maxCopies\": 2"), content).Content;
        var generator = new ContractGenerator(content, [content.Template("raider-sweep")!], recipes: unaffordable);

        var contracts = Enumerable.Range(0, 20).SelectMany(seed => generator.Generate(seed, 4, ReputationFixtures.Reputation(standings: ("raiders", -5)))).ToList();

        contracts.Select(c => c.TargetId).Should().Contain("raiders");
        contracts.Should().BeEquivalentTo(Enumerable.Range(0, 20).SelectMany(seed => generator.Generate(seed, 4)), o => o.WithStrictOrdering().Excluding(c => c.Stakes));
    }

    // Under ceiling 5 the fixture bands offer: Hunted one below the ceiling, Hostile both evenly, Neutral the ceiling.
    [TestCase(-10, new[] { 4 }, 0.5)]
    [TestCase(-5, new[] { 4, 5 }, 1)]
    [TestCase(0, new[] { 5 }, 1)]
    public void GenerateBoard_OffersTheDifficultiesAndPayOfTheEmployersBand(int standing, int[] difficulties, double pay)
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithRaiders, FactionFixtures.HumanFactions()).Content!;
        var generator = new ContractGenerator(content, content.Templates);
        var reputation = ReputationFixtures.Reputation(20, standings: ("militia", standing));

        var contracts = Enumerable.Range(0, 100).Select(seed => generator.GenerateBoard(seed, 2, reputation)[0])
            .Where(c => c.EmployerId == "militia").ToList();

        contracts.Select(c => c.Difficulty).Distinct().Should().BeEquivalentTo(difficulties);
        contracts.Should().OnlyContain(c => c.Pay == (content.Template(c.TemplateId)!.BasePay + 1000 * c.Difficulty) * pay && c.BonusPerObjective == 500 * pay);
    }

    [Test]
    public void GenerateBoard_DrawsEmployersByTheirShareOfTheTemplates()
    {
        var generator = new ContractGenerator(Content, Content.Templates);

        // The militia posts the town sweep alone and the gateway raid with the broker: three quarters.
        Enumerable.Range(0, 1000).Count(seed => generator.GenerateBoard(seed, 1, ReputationFixtures.Reputation())[0].EmployerId == "militia")
            .Should().BeInRange(700, 800);
    }

    [Test]
    public void GenerateBoard_TakesTheNearestDifficultyOfTheTemplatesInReach()
    {
        var content = ContractFixtures.Parse(WithGatewayFrom4).Content!;
        var generator = new ContractGenerator(content, content.Templates);
        List<Contract> Boards(int notoriety) =>
            Enumerable.Range(0, 100).SelectMany(seed => generator.GenerateBoard(seed, 1, ReputationFixtures.Reputation(notoriety))).ToList();

        // Under ceiling 3 only the militia's town sweep, of difficulty 1 and 2, is in reach; under ceiling 5 the only
        // contract of the board is the easy one, of difficulty 1 or 2.
        Boards(6).Should().OnlyContain(c => c.TemplateId == "town-sweep" && c.EmployerId == "militia" && c.Difficulty == 2);
        Boards(20).Should().OnlyContain(c => c.TemplateId == "town-sweep").And.Contain(c => c.Difficulty == 1).And.Contain(c => c.Difficulty == 2);
    }

    [Test]
    public void GenerateBoard_LeavesATemplateInReachForTheEasySlot()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithRaiders.Replace("\"min\": 2, \"max\": 5", "\"min\": 4, \"max\": 5"), FactionFixtures.HumanFactions()).Content!;
        var generator = new ContractGenerator(content, [content.Template("raider-sweep")!, content.Template("gateway-raid")!]);

        Enumerable.Range(0, 50).Select(seed => generator.GenerateBoard(seed, 2, ReputationFixtures.Reputation(20)))
            .Should().OnlyContain(b => b[0].TemplateId == "gateway-raid" && b[1].TemplateId == "raider-sweep" && b[1].Difficulty <= 2);
    }

    [Test]
    public void GenerateBoard_IsFullWhenTemplatesRunOutOrAreAllAboveTheCeiling()
    {
        var content = ContractFixtures.Parse(WithGatewayFrom4).Content!;
        var reputation = ReputationFixtures.Reputation();

        new ContractGenerator(Content, Content.Templates).GenerateBoard(7, 4, reputation).Select(c => c.TemplateId).Distinct().Should().HaveCount(2);
        new ContractGenerator(content, [content.Template("gateway-raid")!]).GenerateBoard(7, 3, reputation)
            .Should().HaveCount(3).And.OnlyContain(c => c.Difficulty == 4);
    }

    [Test]
    public void GenerateBoard_PostsATypeAtMostTwiceWhileOthersAreLeft()
    {
        var boards = Boards(4, ("strike", "A"), ("strike", "B"), ("strike", "C"), ("strike", "D"), ("recovery", "E"), ("defence", "F"));

        boards.Should().OnlyContain(b => b.Count(c => c.Type == "strike") == 2 && b.Count(c => c.Type == "recovery") == 1 && b.Count(c => c.Type == "defence") == 1);
    }

    [Test]
    public void GenerateBoard_PostsAMapOnceWhileOthersAreLeft()
    {
        var boards = Boards(2, ("strike", "A"), ("recovery", "A"), ("installations", "A"), ("defence", "B"));

        boards.Should().OnlyContain(b => b.Count(c => c.Map == "A") == 1 && b.Count(c => c.Map == "B") == 1);
        boards.SelectMany(b => b).Select(c => c.TemplateId).Distinct().Should().HaveCount(4);
    }

    [Test]
    public void GenerateBoard_RepeatsATypeOrMapOnceNoOtherIsLeft()
    {
        Boards(3, ("strike", "A"), ("strike", "B"), ("strike", "C"), ("strike", "A"))
            .Should().OnlyContain(b => b.Select(c => c.Map).Distinct().Count() == 3);
        Boards(5, ("strike", "A"), ("strike", "A"), ("strike", "A"), ("recovery", "A"))
            .Should().OnlyContain(b => b.Count == 5 && b.Select(c => c.TemplateId).Distinct().Count() == 4);
    }

    [Test]
    public void GenerateBoard_KeepsToTheMapLimitBeforeTheTypeLimit()
    {
        var boards = Boards(3, ("strike", "A"), ("strike", "B"), ("strike", "C"), ("recovery", "A"));

        // With the strikes of A and one other map posted, the third strike is on a new map and the recovery on A isn't.
        boards.Should().OnlyContain(b => b.Select(c => c.Map).Distinct().Count() == 3);
        boards.Should().Contain(b => b.All(c => c.Type == "strike"));
    }

    [Test]
    public void GenerateBoard_IsDeterministicPerSeedAndReputation()
    {
        var (_, _, _, generator) = Shipped();
        IReadOnlyList<Contract> Board(long seed, int notoriety, int standing) => generator.GenerateBoard(seed, 5, ShippedReputation(notoriety, standing));

        Board(42, 50, 0).Should().BeEquivalentTo(Board(42, 50, 0), o => o.WithStrictOrdering());
        Board(42, 50, 0).Should().NotBeEquivalentTo(Board(43, 50, 0));
        Board(42, 50, 0).Should().NotBeEquivalentTo(Board(42, 0, 0));
        Board(42, 50, 0).Should().NotBeEquivalentTo(Board(42, 50, -50));
    }

    // Templates by their days from the outfit, no two of a map, and the offers within a day, at 2 or 3 days and farther.
    [TestCase(new[] { 0, 1, 1, 1, 2, 2, 3, 3, 4, 5 }, new[] { 3, 3, 1 })]
    [TestCase(new[] { 1, 2, 2, 3, 3, 3, 4, 5 }, new[] { 1, 5, 1 })]
    [TestCase(new[] { 0, 0, 1, 3, 4, 5, 5, 6 }, new[] { 3, 1, 3 })]
    [TestCase(new[] { 0, 0, 1, 1, 2, 2, 3, 3 }, new[] { 3, 4, 0 })]
    [TestCase(new[] { 0, 0, 1, 1, 1, 2, 3, 3 }, new[] { 4, 3, 0 })]
    [TestCase(new[] { 0, 0, 0, 0, 0, 3, 4, 5, 6 }, new[] { 3, 1, 3 })]
    public void GenerateBoard_TakesTheOffersOfEachRing_AndPassesOnThoseItHasNoTemplateFor(int[] days, int[] offers)
    {
        string[] types = ["strike", "recovery", "defence", "installations", "convoy"];
        var sweep = Content.Template("town-sweep")!;
        var templates = days.Select((d, i) => sweep with { Id = $"sweep-{i}", Type = types[i % types.Length], Map = $"{i}" }).ToList();
        var generator = new ContractGenerator(Content, templates);
        var rules = new BoardRules([new BoardRing(3, 1), new BoardRing(3, 3), new BoardRing(1)], 7);

        foreach (var seed in Enumerable.Range(0, 50))
        {
            var board = generator.GenerateBoard(seed, rules, ReputationFixtures.Reputation(20), t => days[templates.IndexOf(t)]);

            var rings = board.Select(c => rules.RingOf(days[int.Parse(c.Map)])).ToList();
            Enumerable.Range(0, 3).Select(ring => rings.Count(r => r == ring)).Should().Equal(offers);
            board.Should().OnlyContain(c => c.Stakes == ReputationFixtures.Reputation(20).StakesOf(c, c == board[2]), "the easy one is the last of the first ring");
        }
    }

    [Test]
    public void GenerateBoard_PostsMoreForAndAgainstWhoHasTheSector_AndPaysMoreWhereItIsContested()
    {
        var (contracts, _, _, generator) = Shipped();
        var shipped = WorldFixtures.Shipped();
        var dunes = shipped.Sector("open-dunes")!;
        // Without frontline contracts, which take the only place of such a board.
        List<Contract> Boards(SectorState state) => Enumerable.Range(0, 400)
            .Select(seed => generator.GenerateBoard(seed, contracts.Board with { Rings = [new BoardRing(1)], Frontline = new BoardFrontline(0, 0) }, ShippedReputation(0, 0), _ => 0, _ => state)[0]).ToList();
        int Posted(IEnumerable<Contract> board, string employer) => board.Count(c => c.EmployerId == employer);
        int Fought(IEnumerable<Contract> board, string target) => board.Count(c => c.TargetId == target);

        var militia = Boards(new SectorState(dunes, shipped.Holder("militia")!, null));
        var uee = Boards(new SectorState(dunes, shipped.Holder("uee")!, null));
        var contested = Boards(new SectorState(dunes, shipped.Holder("militia")!, new SectorContest(shipped.Holder("coalition")!, 5)));

        Posted(militia, "militia").Should().BeGreaterThan(Posted(uee, "militia") * 2);
        Posted(uee, "uee").Should().BeGreaterThan(Posted(militia, "uee") * 2);
        Posted(contested, "coalition").Should().BeGreaterThan(Posted(militia, "coalition"));
        Fought(contested, "coalition").Should().BeGreaterThan(Fought(uee, "coalition"));
        contested.Select(c => c.EmployerId).Distinct().Should().BeEquivalentTo(contracts.Employers.Select(e => e.Id), "nobody is left out");

        var quiet = Boards(new SectorState(dunes, new Holder("nobody", []), null));
        var fought = Boards(new SectorState(dunes, new Holder("nobody", []), new SectorContest(new Holder("nobody else", []), 5)));
        fought.Zip(quiet).Should().OnlyContain(pair => pair.First.TemplateId == pair.Second.TemplateId
                                                       && Math.Abs(pair.First.Pay - 1.1 * pair.Second.Pay) <= 100
                                                       && Math.Abs(pair.First.BonusPerObjective - 1.1 * pair.Second.BonusPerObjective) <= 50);
    }

    [Test]
    public void ShippedContent_PostsFullBoardsUnderTheCeilingFromEverySectorAtEveryReputation()
    {
        var (contracts, _, _, generator) = Shipped();
        var rules = ReputationFixtures.Shipped().Rules!;
        var days = WorldFixtures.Shipped().Sectors.Select(s => BoardFixtures.DaysFrom(s.Id)).ToList();

        foreach (var step in rules.Notoriety.Ceilings)
        foreach (var band in rules.Standing.Bands)
        {
            var reputation = ShippedReputation(step.From, band.From);
            var boards = Enumerable.Range(0, 8 * days.Count)
                .Select(seed => generator.GenerateBoard(seed, contracts.Board, reputation, days[seed % days.Count], BoardFixtures.SectorsAfter(seed, seed))).ToList();
            var because = $"of ceiling {step.Difficulty} and band {band.Name}";

            boards.Should().OnlyContain(b => b.Count == 7 && b.Select(c => c.TemplateId).Distinct().Count() == 7 && b.Select(c => c.Id).Distinct().Count() == 7, because);
            boards.Should().OnlyContain(b => b.Select(c => c.Map).Distinct().Count() == 7 && b.GroupBy(c => c.Type).All(g => g.Count() <= 2), because);
            boards.SelectMany(b => b).Should().OnlyContain(c => c.Difficulty >= contracts.Template(c.TemplateId)!.Difficulty.Min
                                                                && c.Difficulty <= contracts.Template(c.TemplateId)!.Difficulty.Max
                                                                && c.Difficulty <= step.Difficulty
                                                                && contracts.Employer(c.EmployerId)!.IsHostileTo(c.TargetId)
                                                                && c.Force != null, because);
            boards.SelectMany(b => b).Select(c => c.EmployerId).Distinct().Should().BeEquivalentTo(contracts.Employers.Select(e => e.Id), because);

            var hasEasySlot = step.Difficulty >= 4;
            boards.SelectMany(b => b.Where((_, i) => !hasEasySlot || i != 2)).Should().OnlyContain(c => c.Stakes == reputation.StakesOf(c, false), because);
            if (!hasEasySlot)
                continue;
            boards.Select(b => b[2]).Should().OnlyContain(c => c.Stakes == reputation.StakesOf(c, true) && c.Stakes.NotorietyGain == 1 && c.Stakes.StandingGain <= 1, because);
            boards.Select(b => b[2].Difficulty).Distinct().Should().BeEquivalentTo(Enumerable.Range(1, step.Difficulty - 3), because);
        }
    }

    [TestCase(1, new[] { 0 })]
    [TestCase(2, new[] { 0, 1 })]
    [TestCase(3, new[] { 0, 1, 2 })]
    [TestCase(4, new[] { 0, 1, 2, 3 })]
    public void ShippedContent_PostsFullBoardsWithDuelsUpToTheSquadLimit(int squadLimit, int[] squadmates)
    {
        var (contracts, forces, recipes, _) = Shipped();
        var generator = new ContractGenerator(contracts, contracts.Templates, forces, recipes, squadLimit: squadLimit);

        var boards = ReputationFixtures.Shipped().Rules!.Notoriety.Ceilings
            .SelectMany(step => Enumerable.Range(0, 140).Select(seed =>
                generator.GenerateBoard(seed, contracts.Board, ShippedReputation(step.From, 0), BoardFixtures.DaysFrom("canyons")))).ToList();

        boards.Should().OnlyContain(b => b.Select(c => c.TemplateId).Distinct().Count() == 7);
        boards.SelectMany(b => b).Where(c => c.Type == "duel").Select(c => c.MaxSquadmates!.Value).Distinct().Should().BeEquivalentTo(squadmates);
    }

    [Test]
    public void ShippedContent_FieldsForcesOnMostBoardsFromEachTargetsOwnCatalogue()
    {
        var (contracts, forces, recipes, generator) = Shipped();

        var boards = Enumerable.Range(0, 400).Select(seed => generator.Generate(seed, 5)).ToList();

        generator.Withheld.Should().BeEmpty();
        boards.Count(b => b.Any(c => c.Force != null)).Should().BeGreaterThan(boards.Count * 9 / 10);
        boards.SelectMany(b => b).Where(c => contracts.Template(c.TemplateId)!.Forces.Any(id => forces.Force(id)!.Faction == c.TargetId))
            .Should().NotBeEmpty().And.OnlyContain(c => c.Force != null && c.Force.Origin == null);
        var generated = boards.SelectMany(b => b).Where(c => c.Force?.Origin != null).ToList();
        generated.Select(c => c.TargetId).Distinct().Should().BeEquivalentTo("hive-industrial", "hive-haven", "militia", "uee", "coalition", "raiders");
        generated.Where(c => contracts.Faction(c.TargetId)!.FieldsVariants)
            .Should().OnlyContain(c => !c.Force!.Ambient && c.Enemies.EnemyType == null && c.Force.GroupNames.Count == 0);
        generated.Select(c => c.Force!.Origin!.Recipe).Distinct().Should().BeEquivalentTo("garrison", "dug-in", "picketed", "hunters", "counterattack", "last-ring",
            "rolling", "drops", "pit", "assassination", "assassination-visit", "assassination-leader", "assassination-elite", "ambush", "endless-waves", "waves", "siege-guns", "landings", "convoy", "road-block", "gauntlet", "cut-off", "relay", "crossroads", "overrun", "gate", "marks", "front-attack", "front-defence", "duel-1", "duel-2", "duel-3", "duel-4");
        foreach (var contract in generated)
        {
            var catalogue = contracts.Faction(contract.TargetId)!.Units.ToDictionary(u => u.Group);
            var force = contract.Force!;
            force.Start.Concat(force.Reinforcements.Select(r => r.Spawn)).SelectMany(s => s.Groups).Should().OnlyContain(g => catalogue.ContainsKey(g));
            var recipe = recipes.Recipe(force.Origin!.Recipe)!;
            var exactSize = recipe.StartUnits;
            var budget = recipes.Budget.At(contract.Difficulty);
            force.Origin.StartThreat.Should().BeLessThanOrEqualTo(
                (int)((exactSize != null ? budget : Sized(budget, contracts.Faction(contract.TargetId)!, contract.Difficulty)) * recipe.BudgetFactor));
            force.Origin.StartUnits.Should().BeLessThanOrEqualTo(recipes.Guardrails.MaxStartUnits);
            if (exactSize is { } exact)
                force.Origin.StartUnits.Should().Be(exact);
            else if (!force.Ambient)
                force.Origin.StartUnits.Should().BeGreaterThanOrEqualTo(recipes.Guardrails.MinStartUnits);
        }
    }

    [TestCase(0)]
    [TestCase(27)]
    [TestCase(86)]
    public void ShippedContent_FieldsNoRecipeOnMoreThanHalfOfTheDefences(int notoriety)
    {
        var (contracts, _, _, generator) = Shipped();

        var defences = Enumerable.Range(0, 1500).SelectMany(seed => generator.GenerateBoard(seed, 5, ShippedReputation(notoriety, 0)))
            .Where(c => c.Type == "defence").ToList();

        defences.Should().HaveCountGreaterThan(100);
        defences.GroupBy(c => c.Force!.Origin!.Recipe).Should().OnlyContain(recipe => recipe.Count() <= defences.Count * 0.5);
    }

    [Test]
    public void ShippedContent_PostsEveryMissionTypeWithAFittingForce()
    {
        var (contracts, _, _, generator) = Shipped();

        var board = Enumerable.Range(0, 400).SelectMany(seed => generator.Generate(seed, 5)).ToList();

        board.Select(c => c.Type).Distinct().Should().BeEquivalentTo(ContractTemplate.MissionTypes);
        board.Should().OnlyContain(c => c.Type == contracts.Template(c.TemplateId)!.Type);
        board.Where(c => c.Type == "convoy").Should().OnlyContain(c => c.Force!.Start.Any(s => s.Order == ForceOrder.Convoy));
        board.Where(c => c.Type == "defence").Should().OnlyContain(c => c.Force!.Reinforcements.Any(r => r.Spawn.Order == ForceOrder.Assault)
                                                                     && c.Objectives.Any(o => o.Required && o.Spec!.Kind == ObjectiveKind.Protect));
        board.Where(c => c.Type == "recovery").Should().Contain(c => c.Objectives.Any(o => o.Spec != null && o.Spec.Kind == ObjectiveKind.Recover));
        board.Where(c => c.TemplateId == "foreman-hit").Should().OnlyContain(c => c.Force!.Origin!.Recipe == "assassination-leader");
        board.Where(c => c.Type == "duel").Select(c => c.MaxSquadmates).Distinct().Should().BeEquivalentTo(new int?[] { 0, 1, 2, 3 });
        board.Where(c => c.Type == "duel").Should().OnlyContain(c => !c.Force!.Ambient && c.Force.Reinforcements.Count == 0 && c.Force.IsFinite
                                                                   && c.Force.Origin!.StartUnits == c.MaxSquadmates + 1
                                                                   && c.Force.Start.All(s => s.Order == ForceOrder.Hunt && s.Target));
        board.Where(c => c.Type == "duel").Select(c => c.TargetId).Distinct().Should().Contain(t => contracts.Faction(t)!.FieldsVariants)
            .And.Contain(t => !contracts.Faction(t)!.FieldsVariants);
    }

    [Test]
    public void ShippedContent_FieldsEveryDuelTemplatesExactSizeAgainstEveryTargetAtEveryDifficulty()
    {
        var (contracts, _, recipes, _) = Shipped();
        var forces = new ForceGenerator(recipes);

        var duels = contracts.Templates.Where(t => t.Type == "duel").ToList();

        duels.Select(t => t.MaxSquadmates).Should().BeEquivalentTo(new int?[] { 0, 1, 2, 3 });
        foreach (var template in duels)
        foreach (var target in template.Targets.Select(contracts.Faction))
        foreach (var difficulty in Enumerable.Range(template.Difficulty.Min, template.Difficulty.Max - template.Difficulty.Min + 1))
        foreach (var seed in Enumerable.Range(0, 25))
            forces.Generate(recipes.Recipe(template.Recipe!)!, target!, difficulty, new SeededRandom(seed))!.Origin!.StartUnits.Should()
                .Be(template.MaxSquadmates!.Value + 1, $"{template.Id} against {target!.Id} at difficulty {difficulty}");
    }

    [Test]
    public void ShippedContent_FieldsACommandSquadOfEveryTargetOfEveryHitAtEveryDifficulty()
    {
        var (contracts, _, recipes, generator) = Shipped();
        var generated = new ForceGenerator(recipes);

        var hits = contracts.Templates.Where(t => t.Recipe is "assassination" or "assassination-visit" or "assassination-elite").ToList();

        hits.SelectMany(t => t.Targets).Distinct().Should().BeEquivalentTo("raiders", "coalition", "militia", "uee");
        foreach (var template in hits)
        foreach (var target in template.Targets.Select(contracts.Faction))
        foreach (var difficulty in Enumerable.Range(template.Difficulty.Min, template.Difficulty.Max - template.Difficulty.Min + 1))
        {
            var squads = Enumerable.Range(0, 100).Select(seed => generated.Generate(recipes.Recipe(template.Recipe!)!, target!, difficulty, new SeededRandom(seed))).ToList();
            var because = $"{template.Id} against {target!.Id} at difficulty {difficulty}";
            squads.Should().OnlyContain(f => f != null && template.Objectives.All(o => o.Spec == null || f.Fields(o.Spec.Tag)), because);
            squads.Select(f => f!.Start.Single(s => s.Tag == "command")).Should().OnlyContain(s => s.Count == 1 && s.Groups.Count >= 2, because);
            var tiers = target.Units.ToDictionary(u => u.Group, u => u.Tier);
            var heavies = difficulty < 4 ? 0 : difficulty < 7 || template.Recipe == "assassination-elite" ? 1 : 2;
            var bossLed = template.Recipe == "assassination-elite" && target.Units.Any(u => u.Tier == 4 && u.MinDifficulty <= difficulty);
            squads.Select(f => f!.Start.Single(s => s.Tag == "command").Groups.Select(g => tiers[g]).ToList())
                .Should().OnlyContain(s => bossLed ? s.Contains(4) : s.Count(t => t == 3) >= heavies, because);
        }

        Enumerable.Range(0, 400).SelectMany(seed => generator.Generate(seed, 5)).Where(c => hits.Any(t => t.Id == c.TemplateId))
            .Should().NotBeEmpty().And.OnlyContain(c => !c.UnfieldedObjectives().Any());
    }

    [Test]
    public void ShippedContent_FieldsTheForemanWithASmallerForceThanAFullHitThatGrowsWithTheDifficulty()
    {
        var (contracts, _, recipes, _) = Shipped();
        var forces = new ForceGenerator(recipes);
        var template = contracts.Template("foreman-hit")!;
        var industrial = contracts.Faction(template.Targets.Single())!;
        List<ContractForce?> Fielded(string recipe, int difficulty) => Enumerable.Range(0, 300)
            .Select(seed => forces.Generate(recipes.Recipe(recipe)!, industrial, difficulty, new SeededRandom(seed), true)).ToList();

        var threats = new List<double>();
        foreach (var difficulty in Enumerable.Range(template.Difficulty.Min, template.Difficulty.Max - template.Difficulty.Min + 1))
        {
            var fielded = Fielded(template.Recipe!, difficulty);
            fielded.Should().NotContainNulls($"at difficulty {difficulty}");
            fielded.Select(f => f!.Start.Single(s => s.Tag == "command")).Should().OnlyContain(
                s => s.Counted("leader") == 1 && industrial.Units.Single(u => u.Group == s.Groups[0]).Tier == 3, $"at difficulty {difficulty}");
            threats.Add(fielded.Average(f => f!.Origin!.StartThreat));
            threats.Last().Should().BeInRange(0.5 * Fielded("assassination", difficulty).Average(f => f!.Origin!.StartThreat),
                0.9 * Fielded("assassination", difficulty).Average(f => f!.Origin!.StartThreat), $"at difficulty {difficulty}");
        }

        threats.Should().BeInAscendingOrder();
    }

    [TestCase("industrial-convoy", "", 3, 13)]
    [TestCase("industrial-twin-convoy", "", 3, 8)]
    [TestCase("industrial-twin-convoy", "second", 3, 7)]
    public void ShippedContent_GuardsTheHiveConvoysWithMoreEscortsTheHigherTheDifficulty(string id, string column, int fewest, int most)
    {
        var (_, forces, recipes, _) = Shipped();
        List<ContractForce> Fielded(int difficulty) => Enumerable.Range(0, 200)
            .Select(seed => forces.Resolve(forces.Force(id)!, difficulty, [], new SeededRandom(seed))!).ToList();
        int Escorts(ContractForce force) => force.Start.Concat(force.Reinforcements.Select(r => r.Spawn))
            .Where(s => s.Order == ForceOrder.Escort && (s.Column ?? "") == column).Sum(s => s.Count * s.Groups.Count);

        var means = Enumerable.Range(1, 10).Select(difficulty => Fielded(difficulty).Average(Escorts)).ToList();

        means.Should().BeInAscendingOrder();
        Fielded(1).Select(Escorts).Distinct().Should().Equal(fewest);
        Fielded(10).Select(Escorts).Distinct().Should().Equal(most);
        // A crawler group is five units, every other group of these forces one.
        Fielded(10).Should().OnlyContain(f => f.Start.Concat(f.Reinforcements.Select(r => r.Spawn))
            .Sum(s => s.Count * s.Groups.Count * (s.Order == ForceOrder.Convoy ? 5 : 1)) <= recipes.Guardrails.MaxLiving);
    }

    [Test]
    public void ShippedContent_FieldsWhatEveryStageOfAStagedTemplateAsksForAgainstEveryTargetAtEveryDifficulty()
    {
        var (contracts, _, recipes, generator) = Shipped();
        var generated = new ForceGenerator(recipes);

        var staged = contracts.Templates.Where(t => t.IsStaged).ToList();

        staged.Select(t => t.Id).Should().BeEquivalentTo("gun-yard", "one-door", "four-roads", "burn-the-stores", "gate-guns", "three-marks", "closed-road", "compound-push", "between-the-walls", "up-the-lane", "free-passage", "opposite-trench", "old-key");
        foreach (var template in staged)
        foreach (var target in template.Targets.Select(contracts.Faction))
        foreach (var difficulty in Enumerable.Range(template.Difficulty.Min, template.Difficulty.Max - template.Difficulty.Min + 1))
        {
            var because = $"{template.Id} against {target!.Id} at difficulty {difficulty}";
            var forces = Enumerable.Range(0, 100).Select(seed => generated.Generate(recipes.Recipe(template.Recipe!)!, target, difficulty, new SeededRandom(seed))).ToList();
            forces.Should().OnlyContain(f => f != null, because);
            forces.Should().OnlyContain(f => template.Objectives.Where(o => o.Spec != null && o.Spec.Kind == ObjectiveKind.Destroy).All(o => f!.Fields(o.Spec!.Tag)), because);
            if (template.Objectives.Any(o => o.Stage > 1 && o.Spec?.Protect != null))
                forces.Should().OnlyContain(f => f!.Reinforcements.Count(r => r.Spawn.Order == ForceOrder.Assault && r.When.Kind == ForceTriggerKind.ObjectiveGroup) >= 3, because);
        }

        Enumerable.Range(0, 400).SelectMany(seed => generator.Generate(seed, 5)).Where(c => c.IsStaged)
            .Should().OnlyContain(c => staged.Any(t => t.Id == c.TemplateId) && !c.UnfieldedObjectives().Any()).And.HaveCountGreaterThan(20);
    }

    [Test]
    public void ShippedContent_FieldsAColumnOfOneChassisOfEveryHumanFactionAtEveryDifficulty()
    {
        var (contracts, _, recipes, _) = Shipped();
        var forces = new ForceGenerator(recipes);
        var recipe = recipes.Recipe("convoy")!;
        var human = contracts.Factions.Where(f => f.FieldsVariants).ToList();

        human.Select(f => f.Id).Should().BeEquivalentTo("raiders", "coalition", "militia", "uee");
        foreach (var faction in human)
        foreach (var difficulty in Enumerable.Range(1, 10))
        {
            var because = $"of {faction.Id} at difficulty {difficulty}";
            var fielded = Enumerable.Range(0, 100).Select(seed => forces.Generate(recipe, faction, difficulty, new SeededRandom(seed))).ToList();
            fielded.Should().NotContainNulls(because);
            var columns = fielded.Select(f => f!.Start.Single(s => s.Order == ForceOrder.Convoy)).ToList();

            columns.Should().OnlyContain(c => c.Count == 1 && c.Groups.Distinct().Count() == 1 && c.Counted("marked") == 3, because);
            columns.Should().OnlyContain(c => c.Groups.Count == 3 + c.Counted("plain") && c.Counted("plain") >= (difficulty < 3 ? 0 : difficulty < 4 ? 1 : 2), because);
            columns.SelectMany(c => c.Groups).Should().OnlyContain(g => faction.Units.Single(u => u.Group == g).Roles.Contains("transport"), because);
            fielded.Should().OnlyContain(f => f!.Start.Single(s => s.Order == ForceOrder.Escort).Counted("escort") >= 2, because);
            recipe.Start.Sum(s => recipes.Counted(s, "marked", difficulty)).Should().Be(3, because);
        }
    }

    [Test]
    public void ShippedContent_GeneratesEveryOfferedRecipeAndAForceForEveryContract()
    {
        var (contracts, _, recipes, generator) = Shipped();
        var forces = new ForceGenerator(recipes);

        var offered = (from template in contracts.Templates
            from target in template.Targets
            from recipe in recipes.For(template)
            from difficulty in Enumerable.Range(template.Difficulty.Min, template.Difficulty.Max - template.Difficulty.Min + 1)
            let faction = contracts.Faction(target)!
            where forces.CanField(recipe, faction, difficulty)
            select (recipe, faction, difficulty)).Distinct().ToList();
        offered.Should().NotBeEmpty();
        foreach (var (recipe, faction, difficulty) in offered)
            Enumerable.Range(0, 100).Should().OnlyContain(seed => forces.Generate(recipe, faction, difficulty, new SeededRandom(seed)) != null,
                $"{faction.Id} fields {recipe.Id} at difficulty {difficulty}");

        var board = Enumerable.Range(0, 2000).SelectMany(seed => generator.Generate(seed, 5)).ToList();
        board.Should().OnlyContain(c => c.Force != null);
        board.Where(c => c.Force?.Origin?.Recipe == "endless-waves").Should().NotBeEmpty().And.OnlyContain(c => !c.Force!.IsFinite);
    }

    [TestCase("garrison")]
    [TestCase("counterattack")]
    [TestCase("last-ring")]
    public void ShippedContent_OffersEveryTargetForcesUpToDifficulty8ThatFieldItsBosses(string recipeId)
    {
        var (contracts, _, recipes, generator) = Shipped();
        var forces = new ForceGenerator(recipes);
        var recipe = recipes.Recipe(recipeId)!;

        foreach (var faction in contracts.Factions.Where(f => f.Units.Count > 0))
        {
            var fought = contracts.Templates.Where(t => t.Targets.Contains(faction.Id) && recipes.For(t).Contains(recipe)).ToList();
            foreach (var difficulty in new[] { 6, 7, 8 })
                fought.Should().Contain(t => t.Difficulty.Min <= difficulty && t.Difficulty.Max >= difficulty, $"{faction.Id} is a target at difficulty {difficulty}");

            List<string> Bosses(int difficulty) => Enumerable.Range(0, 300)
                .SelectMany(seed => forces.Generate(recipe, faction, difficulty, new SeededRandom(seed))!.Reinforcements)
                .Where(r => r.Spawn.Squad == "boss").SelectMany(r => r.Spawn.Groups).Distinct().ToList();
            foreach (var difficulty in new[] { 6, 7, 8 })
                Bosses(difficulty).Should().BeEquivalentTo(faction.Units.Where(u => u.Tier == 4 && u.MinDifficulty <= difficulty).Select(u => u.Group),
                    $"{faction.Id}'s bosses are fielded at difficulty {difficulty}");
        }

        var hard = Enumerable.Range(0, 2000).SelectMany(seed => generator.Generate(seed, 5)).Where(c => c.Difficulty >= 7).ToList();
        hard.Select(c => c.EmployerId).Distinct().Should().BeEquivalentTo(contracts.Factions.Where(f => f.IsEmployer).Select(f => f.Id));
    }

    [Test]
    public void Importing_LeavesTheImportedUnitsThatArentAvailableOutOfEveryFaction()
    {
        var (contracts, _, _, _) = Shipped();

        contracts.Importing(_ => true, out _).Should().BeSameAs(contracts);
        contracts.Importing(_ => false, out var notes).Faction("hive-industrial")!.Unit("scavenger-2arms").Should().BeNull();
        notes.Should().ContainSingle().Which.Should().Contain("'scavenger-2arms'");
    }

    [Test]
    public void ShippedContent_BuysTheScavengerRkWithTheBossShareAtDifficulty8()
    {
        var (contracts, _, recipes, _) = Shipped();
        var boss = recipes.Recipe("garrison")!.Reinforcements.Single(r => r.Spawn.Share > 1);

        contracts.Faction("hive-industrial")!.Unit("scavenger-rk")!.Should().BeEquivalentTo(new { Threat = 214, MinDifficulty = 8 });
        (recipes.Budget.At(8) * boss.Spawn.Share).Should().BeApproximately(252, 0.01);
    }

    [TestCase("raiders", "hunters", "recovery")]
    [TestCase("militia", "dug-in", "installations")]
    [TestCase("uee", "drops", "strike")]
    [TestCase("coalition", "counterattack", "recovery")]
    [TestCase("hive-haven", "picketed", "installations")]
    [TestCase("hive-industrial", "rolling", "recovery")]
    public void ShippedContent_FightsEachFactionWithItsOwnRecipeMoreOftenThanTheOthers(string target, string recipe, string type)
    {
        var (contracts, forces, recipes, _) = Shipped();
        var generator = new ContractGenerator(contracts, contracts.Templates.Where(t => t.Type == type && t.Recipe == null && t.Forces.Count == 0).ToList(), forces, recipes);

        var board = Enumerable.Range(0, 1000).SelectMany(seed => generator.Generate(seed, 5)).ToList();
        double Share(IEnumerable<Contract> of) => of.Average(c => c.Force!.Origin!.Recipe == recipe ? 1.0 : 0);

        Share(board.Where(c => c.TargetId == target)).Should().BeGreaterThan(1.5 * Share(board.Where(c => c.TargetId != target)));
    }

    [Test]
    public void ShippedContent_BoundsTheStartAtDifficulties1And2AndFieldsHumanTargetsWithTier1AtDifficulty1()
    {
        var (contracts, _, _, generator) = Shipped();

        var board = Enumerable.Range(0, 1000).SelectMany(seed => generator.Generate(seed, 5))
            .Where(c => c.Difficulty <= 2 && c.Force?.Origin != null).ToList();
        int Highest(Contract c) => c.Force!.Start.Concat(c.Force.Reinforcements.Select(r => r.Spawn)).SelectMany(s => s.Groups)
            .Max(g => contracts.Faction(c.TargetId)!.Units.Single(u => u.Group == g).Tier);

        board.Should().OnlyContain(c => c.Force!.Origin!.StartUnits <= Sized(5 + c.Difficulty, contracts.Faction(c.TargetId)!, c.Difficulty));
        board.Where(c => c.Difficulty == 1 && contracts.Faction(c.TargetId)!.FieldsVariants && c.TemplateId != "raider-captain")
            .Select(Highest).Should().NotBeEmpty().And.OnlyContain(tier => tier == 1);
        board.Where(c => c.TemplateId == "raider-captain" && c.Difficulty == 1).Select(Highest).Should().Contain(2);
    }

    [Test]
    public void ShippedContent_KeepsTheStartThreatOfHumanTargetsUnderTheLowDifficultyCaps()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var json = System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "force-recipes.json"));
        var capped = ForceRecipeFile.Parse(json, contracts).Content!;
        var uncapped = ForceRecipeFile.Parse(System.Text.RegularExpressions.Regex.Replace(json, @", ""(maxStartUnits|variantCeiling)"": \d+(?=(, ""variantCeiling"": \d+)? \})", ""), contracts).Content!;
        double Threat(ForceRecipes recipes, string recipe, Faction faction, int difficulty) =>
            Enumerable.Range(0, 200).Select(seed => new ForceGenerator(recipes).Generate(recipes.Recipe(recipe)!, faction, difficulty, new SeededRandom(seed))?.Origin)
                .OfType<ForceOrigin>().Average(o => o.StartThreat);

        uncapped.Band(1).MaxStartUnits.Should().BeNull();
        foreach (var faction in contracts.Factions.Where(f => f.FieldsVariants))
        foreach (var recipe in new[] { "garrison", "dug-in" })
        foreach (var difficulty in new[] { 1, 2 })
            Threat(capped, recipe, faction, difficulty).Should().BeGreaterThan(0.95 * Threat(uncapped, recipe, faction, difficulty), $"of {recipe} by {faction.Id} at {difficulty}");
    }

    [Test]
    public void ShippedContent_LeadsSomeGarrisonGuardsWithAHeavyFromDifficulty4()
    {
        var (contracts, _, recipes, _) = Shipped();
        var forces = new ForceGenerator(recipes);
        var garrison = recipes.Recipe("garrison")!;

        foreach (var faction in contracts.Factions.Where(f => f.Units.Count > 0))
        foreach (var difficulty in new[] { 1, 2, 3, 4, 8 })
        {
            var leaders = Enumerable.Range(0, 100).SelectMany(seed => forces.Generate(garrison, faction, difficulty, new SeededRandom(seed))!.Start)
                .Where(s => s.Squad == "vanguard").Select(s => faction.Units.Single(u => u.Group == s.Groups[0]).Tier).ToList();

            if (difficulty < 4)
                leaders.Should().BeEmpty($"{faction.Id} has no vanguard at difficulty {difficulty}");
            else
                leaders.Should().Contain(3, $"{faction.Id} has tier-3 vanguards at difficulty {difficulty}");
        }
    }

    [Test]
    public void ShippedContent_PostsEveryHumanTargetBesidesDuelsAtEachDifficultyUpTo8()
    {
        var (contracts, _, _, generator) = Shipped();
        var human = contracts.Factions.Where(f => f.FieldsVariants).Select(f => f.Id).ToList();

        var board = Enumerable.Range(0, 2000).SelectMany(seed => generator.Generate(seed, 5)).Where(c => c.Type != "duel").ToList();

        foreach (var difficulty in Enumerable.Range(1, 8))
            board.Where(c => c.Difficulty == difficulty).Select(c => c.TargetId).Should().Contain(human, $"human targets are posted at difficulty {difficulty}");
        board.Where(c => c.Difficulty == 1 && human.Contains(c.TargetId)).Select(c => c.TemplateId).Distinct().Should().HaveCountGreaterThanOrEqualTo(4);
    }

    [Test]
    public void ShippedContent_FillsTheHostilitySpawnsOfEveryOppositionAtEveryDifficulty()
    {
        var (contracts, _, recipes, _) = Shipped();
        var forces = new ForceGenerator(recipes);
        var opposition = contracts.Factions.Where(f => f.Opposition != null).ToList();

        opposition.Select(f => f.Id).Should().BeEquivalentTo("militia", "uee", "coalition", "raiders", "hive-industrial", "hive-haven");
        foreach (var faction in opposition)
        foreach (var difficulty in Enumerable.Range(1, 10))
        foreach (var seed in Enumerable.Range(0, 100))
        {
            var because = $"of {faction.Id} at difficulty {difficulty}, seed {seed}";
            var reinforcements = forces.HostilitySpawns(Hostility.Reinforcements, faction, difficulty, new SeededRandom(seed));
            var killSquad = forces.HostilitySpawns(Hostility.KillSquad, faction, difficulty, new SeededRandom(seed));

            reinforcements.Select(r => r.Spawn.Order).Should().Equal([ForceOrder.Assault], because);
            killSquad.Select(r => r.Spawn.Order).Should().Equal([ForceOrder.Assault, ForceOrder.Hunt], because);
            killSquad[1].Spawn.Should().BeEquivalentTo(new { Squad = "kill-squad", Count = 1, Entry = ForceEntry.Ground }, because);
        }
    }

    [Test]
    public void ShippedContent_FieldsMoreUnitsAtLowDifficultyWithTheBudgetVariants()
    {
        var (contracts, _, recipes, _) = Shipped();
        var forces = new ForceGenerator(recipes);
        var garrison = recipes.Recipe("garrison")!;
        string[] budget = ["tt-boom-b0", "tuv-r0", "scout-car-h0", "cs-gunner-e0", "technical-r0", "badger-pm-r0"];
        var human = contracts.Factions.Where(f => f.FieldsVariants).ToList();

        human.Should().OnlyContain(f => f.Units.Any(u => budget.Contains(u.Variant) && u.Tier == 1));
        foreach (var faction in human)
        {
            var without = faction.Fielding(id => !budget.Contains(id), _ => null, [], out _);
            double Units(Faction f) => Enumerable.Range(0, 200).Average(seed => forces.Generate(garrison, f, 1, new SeededRandom(seed))?.Origin?.StartUnits ?? 0);
            Units(faction).Should().BeGreaterThan(Units(without), $"{faction.Id} fields more units with its budget variants");
        }
    }

    [Test]
    public void ShippedContent_FieldsAGarrisonWithinTheCapsOnEveryDraw()
    {
        var (contracts, _, recipes, _) = Shipped();
        var forces = new ForceGenerator(recipes);
        var garrison = recipes.Recipe("garrison")!;

        foreach (var faction in contracts.Factions.Where(f => f.Units.Count > 0))
        foreach (var difficulty in Enumerable.Range(1, 10))
        foreach (var seed in Enumerable.Range(0, 100))
        {
            var because = $"of {faction.Id} at difficulty {difficulty}, seed {seed}";
            var force = forces.Generate(garrison, faction, difficulty, new SeededRandom(seed));
            force.Should().NotBeNull(because);
            force!.Origin!.StartThreat.Should().BeLessThanOrEqualTo(Sized(recipes.Budget.At(difficulty), faction, difficulty), because);
            force.Origin.StartSquads.Should().BeLessThanOrEqualTo(Sized(recipes.Guardrails.MaxStartSquads, faction, difficulty), because);
            force.Origin.StartUnits.Should().BeInRange(recipes.Guardrails.MinStartUnits,
                System.Math.Min(recipes.Guardrails.MaxStartUnits, Sized(recipes.Band(difficulty).MaxStartUnits ?? recipes.Guardrails.MaxStartUnits, faction, difficulty)), because);
        }
    }

    // A budget or cap at the size of the faction's forces.
    private static int Sized(int amount, Faction faction, int difficulty) => (int)System.Math.Round(amount * faction.ForceSize.At(difficulty), System.MidpointRounding.AwayFromZero);

    // The recipes of 400 town sweeps, naming a recipe or none, against the industrial faction with the recipe factors.
    private static List<string> Sweeps(string factors, string? recipe = null)
    {
        var content = ContractFixtures.Parse(factions: FactionFixtures.Factions(json => json
            .Replace("\"relations\": { \"militia\"", $"\"recipes\": {factors}, \"relations\": {{ \"militia\""))).Content!;
        var sweep = content.Template("town-sweep")! with { Targets = ["industrial"], Recipe = recipe };
        var generator = new ContractGenerator(content, [sweep], recipes: ForceRecipeFixtures.Content());
        return Enumerable.Range(0, 100).SelectMany(seed => generator.Generate(seed, 4)).Select(c => c.Force!.Origin!.Recipe).ToList();
    }

    // Boards of seeds 0 to 49 of templates that differ in their type and map only.
    private static List<IReadOnlyList<Contract>> Boards(int count, params (string Type, string Map)[] templates)
    {
        var sweep = Content.Template("town-sweep")!;
        var generator = new ContractGenerator(Content, templates.Select((t, i) => sweep with { Id = $"sweep-{i}", Type = t.Type, Map = t.Map }).ToList());
        return Enumerable.Range(0, 50).Select(seed => generator.GenerateBoard(seed, count, ReputationFixtures.Reputation())).ToList();
    }

    // The contracts of json among the human factions, with the recipes that list hostility spawns.
    private static (ContractContent Contracts, ForceRecipes Recipes) Hostile(string json)
    {
        var contracts = ContractFixtures.Parse(json, FactionFixtures.HumanFactions()).Content!;
        return (contracts, ForceRecipeFile.Parse(ForceRecipeFixtures.WithHostility, contracts).Content!);
    }

    internal static Reputation ShippedReputation(int notoriety, int standing)
    {
        var rules = ReputationFixtures.Shipped().Rules!;
        return new Reputation(rules, notoriety, rules.Factions.ToDictionary(f => f.Id, _ => standing), CalendarDate.First);
    }

    internal static (ContractContent Contracts, ForceContent Forces, ForceRecipes Recipes, ContractGenerator Generator) Shipped()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var forces = ForceFile.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "forces.json")), contracts).Content!;
        var recipes = ForceRecipeFixtures.Shipped(contracts).Content!;
        return (contracts, forces, recipes, new ContractGenerator(contracts, contracts.Templates, forces, recipes));
    }
}
