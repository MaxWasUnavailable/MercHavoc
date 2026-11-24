using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Tests.Factions;
using MercHavoc.Core.Forces;
using MercHavoc.Core.Reputations;
using MercHavoc.Tests.Contracts;

namespace MercHavoc.Tests.Forces;

public class ForceRecipeFileTests
{
    [Test]
    public void Parse_ReadsBudgetBandsPatternsAndRecipes()
    {
        var file = ForceRecipeFixtures.Parse();

        file.Errors.Should().BeEmpty();
        var content = file.Content!;
        content.Budget.At(1).Should().Be(70);
        content.Budget.At(10).Should().Be(250);
        content.Band(4).Should().BeEquivalentTo(new { Max = 6, Ceiling = 3 });
        content.Pattern("patrol")!.Slots[2].Should().BeEquivalentTo(new SquadSlot(["scout", "swarm"], SlotTier.Drawn, true));
        content.Pattern("boss")!.Slots[0].Tier.Should().Be(new SlotTier(SlotTierKind.Exact, 4));
        var garrison = content.Recipe("garrison")!;
        garrison.Start[0].Should().BeEquivalentTo(new { Patterns = new[] { "patrol" }, Share = 0.6, Target = true, Order = ForceOrder.Defend });
        garrison.Reinforcements[0].Should().BeEquivalentTo(new
        {
            Spawn = new { Patterns = new[] { "heavy" }, Entry = ForceEntry.Pod, MinDifficulty = 4, Chance = 0.5, Target = false },
            Times = new IntRange(1, 1), Notice = "Heavy unit inbound."
        });
        content.Recipe("endless-waves")!.Reinforcements[0].Times.Should().BeNull();
        content.Recipe("duel")!.Start[0].SquadTag.Should().Be("duel-2");
    }

    [Test]
    public void Parse_ReportsBadPatternsAndRecipes()
    {
        var json = ForceRecipeFixtures.Json
            .Replace("{ \"max\": 10, \"ceiling\": 4", "{ \"max\": 9, \"ceiling\": 4")
            .Replace("\"role\": \"boss\"", "\"role\": \"captain\"")
            .Replace("[\"firebase\", \"patrol\"], \"share\": 0.4", "[\"firebase\", \"ambush\"], \"share\": 0.5")
            .Replace("\"objectiveCompleted\": \"required\"", "\"objectiveCompleted\": \"Obj_Radar\"")
            .Replace("{ \"squadTag\": \"duel-2\",", "{ \"squadTag\": \"duel-2\", \"pattern\": \"heavy\", \"at\": \"nearObjective:Obj_Radar\",");
        var contracts = ContractFixtures.Json.Replace("\"type\": \"strike\",", "\"type\": \"strike\", \"recipe\": \"siege\",");

        var file = ForceRecipeFixtures.Parse(json, contracts);

        file.Content.Should().BeNull();
        file.Errors.Should().HaveCount(9)
            .And.Contain(e => e.Contains("difficulty 10"))
            .And.Contain(e => e.Contains("'boss'") && e.Contains("captain"))
            .And.Contain(e => e.Contains("'garrison'") && e.Contains("'ambush'"))
            .And.Contain(e => e.Contains("'garrison'") && e.Contains("more than 1"))
            .And.Contain(e => e.Contains("'garrison'") && e.Contains("\"required\""))
            .And.Contain(e => e.Contains("'duel'") && e.Contains("squadTag"))
            .And.Contain(e => e.Contains("'duel'") && e.Contains("named objective"))
            .And.Contain(e => e.Contains("gateway-raid") && e.Contains("siege"))
            .And.Contain(e => e.Contains("town-sweep") && e.Contains("siege"));
    }

    [Test]
    public void Parse_TakesAReinforcementShareOverTheBudget()
    {
        const string boss = "\"pattern\": \"boss\", \"share\": 1.0";

        var over = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace(boss, "\"pattern\": \"boss\", \"share\": 2"));
        var tooMuch = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace(boss, "\"pattern\": \"boss\", \"share\": 2.1"));
        var start = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace("\"share\": 0.6", "\"share\": 1.2"));

        over.Errors.Should().BeEmpty();
        over.Content!.Recipe("garrison")!.Reinforcements.Should().Contain(r => r.Spawn.Share == 2);
        tooMuch.Errors.Should().ContainSingle().Which.Should().Contain("'garrison'").And.Contain("at most 2");
        start.Errors.Should().Contain(e => e.Contains("start 1") && e.Contains("at most 1"));
    }

    [Test]
    public void Parse_ReadsAPatternsLowestDifficulty()
    {
        const string heavy = "\"id\": \"heavy\",";

        var gated = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace(heavy, heavy + " \"minDifficulty\": 4,"));
        var tooLow = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace(heavy, heavy + " \"minDifficulty\": 0,"));
        var tooHigh = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace(heavy, heavy + " \"minDifficulty\": 11,"));

        gated.Errors.Should().BeEmpty();
        gated.Content!.Pattern("heavy")!.MinDifficulty.Should().Be(4);
        gated.Content.Pattern("patrol")!.MinDifficulty.Should().Be(1);
        foreach (var outside in new[] { tooLow, tooHigh })
            outside.Errors.Should().ContainSingle().Which.Should().Contain("'heavy'").And.Contain("minDifficulty");
    }

    [Test]
    public void Parse_LeavesTheColumnOrdersToHandWrittenForcesAndTakesAssault()
    {
        var convoy = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace("\"order\": \"hunt\" }", "\"order\": \"convoy\" }"));
        var assault = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace("\"order\": \"hunt\" }", "\"order\": \"assault\" }"));

        convoy.Errors.Should().ContainSingle().Which.Should().Contain("'duel'").And.Contain("convoy");
        assault.Errors.Should().BeEmpty();
        assault.Content!.Recipe("duel")!.Start[0].Order.Should().Be(ForceOrder.Assault);
    }

    [Test]
    public void Parse_TakesGuardAndPatrolSpawnsNearTheObjectives()
    {
        var file = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace(
            "\"start\": [ { \"pattern\": \"patrol\", \"share\": 0.6 }, { \"pattern\": [\"firebase\", \"patrol\"], \"share\": 0.4 } ]",
            "\"start\": [ { \"pattern\": \"patrol\", \"share\": 0.6, \"at\": \"objectives\", \"order\": \"guard\" }, " +
            "{ \"pattern\": [\"firebase\", \"patrol\"], \"share\": 0.4, \"order\": \"patrol\" } ]"));

        file.Errors.Should().BeEmpty();
        var start = file.Content!.Recipe("garrison")!.Start;
        start[0].Should().BeEquivalentTo(new { Order = ForceOrder.Guard, At = new ForcePlacement(ForcePlacementKind.Objectives) });
        start[1].Order.Should().Be(ForceOrder.Patrol);
    }

    [Test]
    public void Parse_ReadsAPerRecipeStartUnitCount()
    {
        var file = ForceRecipeFixtures.Parse(contracts: ContractFixtures.WithDuels);

        file.Errors.Should().BeEmpty();
        file.Content!.Recipes.Where(r => r.Id.StartsWith("duel-")).Select(r => (r.Id, r.StartUnits)).Should()
            .Equal(("duel-1", 1), ("duel-2", 2), ("duel-4", 4));
        file.Content.Recipe("garrison")!.StartUnits.Should().BeNull();
    }

    [Test]
    public void Parse_ReportsBadStartUnitCounts()
    {
        var json = ForceRecipeFixtures.Json
            .Replace("\"startUnits\": 1", "\"startUnits\": 0")
            .Replace("\"startUnits\": 2", "\"startUnits\": 25")
            .Replace("\"id\": \"duel-4\", \"label\": \"Duel\", \"missionTypes\": [\"duel\"], \"startUnits\": 4,",
                "\"id\": \"duel-4\", \"label\": \"Duel\", \"missionTypes\": [\"duel\"], \"startUnits\": 4, \"ambient\": true,");

        var file = ForceRecipeFixtures.Parse(json, ContractFixtures.WithDuels);

        file.Content.Should().BeNull();
        file.Errors.Should().Contain(e => e.Contains("'duel-1'") && e.Contains("startUnits"))
            .And.Contain(e => e.Contains("'duel-2'") && e.Contains("startUnits") && e.Contains("24"))
            .And.Contain(e => e.Contains("'duel-4'") && e.Contains("startUnits") && e.Contains("ambient"));
    }

    [Test]
    public void Parse_KeepsAStartUnitCountRecipeToItsStart()
    {
        var json = ForceRecipeFixtures.Json.Replace("\"startUnits\": 1,", """
            "startUnits": 1,
            "reinforcements": [ { "pattern": "heavy", "share": 0.5, "when": { "everySeconds": 60 }, "at": "waveArea" } ],
            """);

        var file = ForceRecipeFixtures.Parse(json, ContractFixtures.WithDuels);

        file.Errors.Should().ContainSingle().Which.Should().Contain("'duel-1'").And.Contain("reinforcement");
    }

    [Test]
    public void Parse_MatchesADuelTemplateToItsRecipesSize()
    {
        var mismatched = ContractFixtures.WithDuels.Replace("\"maxSquadmates\": 1", "\"maxSquadmates\": 2");
        var withoutRecipe = ContractFixtures.WithDuels.Replace("\"type\": \"duel\", \"recipe\": \"duel-1\",", "\"type\": \"duel\",");

        ForceRecipeFixtures.Parse(contracts: mismatched).Errors.Should().ContainSingle()
            .Which.Should().Contain("arena-2v2").And.Contain("maxSquadmates").And.Contain("2 units");
        ForceRecipeFixtures.Parse(contracts: withoutRecipe).Errors.Should().ContainSingle()
            .Which.Should().Contain("arena-1v1").And.Contain("duel").And.Contain("recipe");
    }

    [Test]
    public void Parse_KeepsTheRecipesWhenATemplateHasAProblemWithThem()
    {
        var file = ForceRecipeFixtures.Parse(contracts: ContractFixtures.WithDuels.Replace("\"recipe\": \"duel-1\"", "\"recipe\": \"duel-9\""));

        file.Content.Should().NotBeNull();
        file.FileErrors.Should().BeEmpty();
        file.TemplateProblems.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Template = new { Id = "arena-1v1" }, Problem = "unknown recipe 'duel-9'" });
    }

    [Test]
    public void Parse_ReadsTheHostilitySpawns()
    {
        var file = ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHostility);

        file.Errors.Should().BeEmpty();
        file.Content!.Hostility.Should().HaveCount(2);
        file.Content.Hostility[0].Levels.Should().Equal(Hostility.Reinforcements, Hostility.KillSquad);
        file.Content.Hostility[1].Should().BeEquivalentTo(new
        {
            Levels = new[] { Hostility.KillSquad },
            Reinforcement = new
            {
                Spawn = new { Patterns = new[] { "heavy" }, Share = 0.8, MaxCopies = 1, Order = ForceOrder.Hunt, Target = false },
                When = new ForceTrigger(ForceTriggerKind.AfterSeconds, 150), Times = new IntRange(1, 1), Notice = "Kill squad inbound."
            }
        });
        ForceRecipeFixtures.Content().Hostility.Should().BeEmpty();
    }

    [TestCase("\"levels\": [\"kill-squad\"]", "\"levels\": []", "levels")]
    [TestCase("\"levels\": [\"kill-squad\"]", "\"levels\": [\"hunted\"]", "'hunted'")]
    [TestCase("\"when\": { \"afterSeconds\": 150 }", "\"when\": { \"everySeconds\": 150 }, \"times\": \"forever\"", "forever")]
    [TestCase("\"when\": { \"afterSeconds\": 150 }", "\"when\": { \"afterSeconds\": 150 }, \"respawn\": { \"times\": \"forever\" }", "forever")]
    [TestCase("\"when\": { \"afterSeconds\": 150 }", "\"when\": { \"afterSeconds\": 150 }, \"target\": true", "target")]
    [TestCase("\"pattern\": \"heavy\", \"share\": 0.8", "\"pattern\": \"giants\", \"share\": 0.8", "'giants'")]
    [TestCase("Kill squad inbound.", "{boss} inbound.", "{boss}")]
    public void Parse_ReportsBadHostilitySpawns(string entry, string bad, string error) =>
        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHostility.Replace(entry, bad)).Errors.Should().ContainSingle()
            .Which.Should().Contain("hostility 2").And.Contain(error);

    [Test]
    public void Parse_ReportsAFactionsFactorOnAnUnknownRecipe()
    {
        var contracts = ContractFixtures.Parse(factions: FactionFixtures.Factions(json => json
            .Replace("\"relations\": { \"militia\": \"hostile\", \"haven\"", "\"recipes\": { \"garrison\": 2, \"siege\": 3 }, \"relations\": { \"militia\": \"hostile\", \"haven\""))).Content!;

        ForceRecipeFile.Parse(ForceRecipeFixtures.Json, contracts).Errors.Should().ContainSingle()
            .Which.Should().Contain("'industrial'").And.Contain("'siege'");
    }

    [Test]
    public void ShippedFile_ParsesAgainstTheShippedContracts()
    {
        var file = ForceRecipeFixtures.Shipped(ContractFixtures.Shipped().Content!);

        file.Errors.Should().BeEmpty();
        file.Content!.Recipes.Select(r => r.Id).Should().BeEquivalentTo("garrison", "dug-in", "picketed", "hunters", "counterattack", "last-ring", "rolling",
            "drops", "pit", "ambush", "endless-waves", "waves", "duel-1", "duel-2", "duel-3", "duel-4");
        file.Content.Difficulty.Should().HaveCount(10);
        var generator = new ForceGenerator(file.Content);
        foreach (var faction in FactionFixtures.ShippedFactions().Where(f => f.Units.Count > 0))
        foreach (var recipe in file.Content.Recipes)
        foreach (var difficulty in Enumerable.Range(1, 10))
            Enumerable.Range(0, 50).Should().OnlyContain(seed => generator.Generate(recipe, faction, difficulty, new SeededRandom(seed)) != null,
                $"{faction.Id} fields {recipe.Id} at difficulty {difficulty}");
    }

    [Test]
    public void Parse_NeedsForcesOrARecipeForATypeWithoutADefaultRecipe()
    {
        var contracts = ContractFixtures.Json.Replace("\"map\": \"Small Town\", \"type\": \"strike\",", "\"map\": \"Small Town\", \"type\": \"convoy\",");

        var file = ForceRecipeFixtures.Parse(contracts: contracts);

        file.Errors.Should().ContainSingle().Which.Should().Contain("town-sweep").And.Contain("'convoy'");
        ForceRecipeFixtures.Parse(contracts: contracts.Replace("\"type\": \"convoy\",", "\"type\": \"convoy\", \"recipe\": \"none\",")).Errors.Should().BeEmpty();
    }
}
