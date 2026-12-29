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

    [TestCase(6, 1, null)]
    [TestCase(2, 1, "maxStartUnits")]
    [TestCase(25, 1, "maxStartUnits")]
    [TestCase(6, 3, "variantCeiling")]
    public void Parse_ReadsABandsUnitCapAndVariantCeilingWithinTheGuardrailsAndItsCeiling(int maxStartUnits, int variantCeiling, string? error)
    {
        var json = ForceRecipeFixtures.Json.Replace("{ \"max\": 2, \"ceiling\": 2,",
            $"{{ \"max\": 2, \"ceiling\": 2, \"maxStartUnits\": {maxStartUnits}, \"variantCeiling\": {variantCeiling},");

        var file = ForceRecipeFixtures.Parse(json);

        if (error == null)
            file.Content!.Band(1).Should().BeEquivalentTo(new { MaxStartUnits = maxStartUnits, VariantCeiling = variantCeiling });
        else
            file.Errors.Should().ContainSingle().Which.Should().Contain("difficulty band up to 2").And.Contain(error);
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

    [TestCase("6", null)]
    [TestCase("0", "slot 1: minDifficulty must be from 1 to 10")]
    [TestCase("11", "slot 1: minDifficulty must be from 1 to 10")]
    public void Parse_ReadsASlotsLowestDifficulty(string difficulty, string? problem)
    {
        const string slot = "{ \"role\": [\"scout\", \"swarm\"], \"optional\": true";

        var file = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace(slot, slot + $", \"minDifficulty\": {difficulty}"));

        if (problem == null)
            file.Content!.Pattern("patrol")!.Slots.Select(s => s.MinDifficulty).Should().Equal(1, 1, 6);
        else
            file.Errors.Should().Equal($"squad pattern 'patrol': {problem.Replace("slot 1", "slot 3")}");
    }

    [Test]
    public void Parse_NeedsASlotThatIsntOptionalFromThePatternsLowestDifficulty() =>
        ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace("\"role\": \"boss\", \"tier\": 4", "\"role\": \"boss\", \"tier\": 4, \"minDifficulty\": 2"))
            .Errors.Should().Equal("squad pattern 'boss': needs a slot that isn't optional, at its lowest difficulty too");

    [Test]
    public void Parse_TakesAssaultSpawns()
    {
        var assault = ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json.Replace("\"order\": \"hunt\" }", "\"order\": \"assault\" }"));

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
    public void Parse_ReadsSpawnTags()
    {
        var file = ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHit);

        file.Errors.Should().BeEmpty();
        file.Content!.Recipe("hit")!.Start.Select(s => s.Tag).Should().Equal("command", null);
        file.Content.Recipe("hit")!.Reinforcements.Single().Spawn.Tag.Should().Be("late");
    }

    [TestCase("\"tag\": \"command\"", "\"tag\": \"\"", "recipe 'hit': start 1: tag can't be empty")]
    [TestCase("\"tag\": \"command\"", "\"tag\": \"command\", \"target\": false, \"respawn\": { \"times\": 1 }", "recipe 'hit': start 1: a spawn that respawns can't have a tag")]
    [TestCase("\"notice\": \"Kill squad inbound.\"", "\"notice\": \"Kill squad inbound.\", \"tag\": \"command\"", "hostility 2: can't have a tag")]
    public void Parse_ReportsBadSpawnTags(string entry, string bad, string error)
    {
        var json = ForceRecipeFixtures.With(ForceRecipeFixtures.WithHostility, ForceRecipeFixtures.Hit);
        json.Should().Contain(entry);

        ForceRecipeFixtures.Parse(json.Replace(entry, bad)).Errors.Should().Equal(error);
    }

    [Test]
    public void Parse_ReadsColumns()
    {
        var file = ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithColumn);

        file.Errors.Should().BeEmpty();
        file.Content!.Pattern("freight")!.Slots.Select(s => (s.Tag, s.Same, s.Optional)).Should().Equal(
            ("marked", false, false), ("plain", true, false), ("marked", true, false), ("plain", true, true), ("marked", true, true));
        file.Content.Recipe("column")!.Start.Select(s => (s.Order, s.Speed)).Should().Equal((ForceOrder.Convoy, 1.5), (ForceOrder.Escort, 1));
    }

    [TestCase("{ \"same\": true, \"tag\": \"plain\" }", "{ \"same\": true, \"tag\": \"\" }", "squad pattern 'freight': slot 2: tag can't be empty")]
    [TestCase("{ \"same\": true, \"tag\": \"plain\" }", "{ \"same\": true, \"role\": \"line\" }", "squad pattern 'freight': slot 2: a slot with same takes no role or tier")]
    [TestCase("{ \"role\": [\"line\", \"swarm\"], \"tag\": \"marked\" }", "{ \"same\": true }", "squad pattern 'freight': slot 1: same needs a slot before it")]
    [TestCase("\"swarm\"], \"tag\": \"marked\" }", "\"swarm\"], \"tag\": \"marked\" }, { \"role\": \"line\", \"optional\": true }",
        "squad pattern 'freight': slot 2: a slot others are the same as isn't optional and is there from the pattern's lowest difficulty")]
    [TestCase("\"swarm\"], \"tag\": \"marked\" }", "\"swarm\"], \"tag\": \"marked\" }, { \"role\": \"line\", \"minDifficulty\": 2 }",
        "squad pattern 'freight': slot 2: a slot others are the same as isn't optional and is there from the pattern's lowest difficulty")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"respawn\": { \"times\": 1 }", "recipe 'column': start 1: a spawn that respawns can't have a tag")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"at\": \"sectors\"", "recipe 'column': start 1: a convoy or escort spawn enters at its route's start, so it has no at")]
    [TestCase("\"speed\": 1.5", "\"speed\": 3", "recipe 'column': start 1: speed must be above 0 and at most 2")]
    [TestCase("\"order\": \"convoy\", \"speed\": 1.5", "\"order\": \"hunt\"", "recipe 'column': start 2: an escort spawn needs a convoy spawn of its column in every force that fields it")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"minDifficulty\": 4", "recipe 'column': start 2: an escort spawn needs a convoy spawn of its column in every force that fields it")]
    [TestCase("\"order\": \"escort\", \"column\": \"freight\"", "\"order\": \"escort\"", "recipe 'column': start 2: an escort spawn needs a convoy spawn of its column in every force that fields it")]
    [TestCase("\"order\": \"escort\"", "\"order\": \"escort\", \"onContact\": { \"split\": { } }", "recipe 'column': start 2: onContact split is only for convoy spawns")]
    [TestCase("\"order\": \"convoy\", \"speed\": 1.5", "\"speed\": 1.5", "recipe 'column': start 1: speed is only for convoy and escort spawns")]
    public void Parse_ReportsBadColumns(string entry, string bad, string error)
    {
        ForceRecipeFixtures.WithColumn.Should().Contain(entry);

        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithColumn.Replace(entry, bad)).Errors.Should().Contain(error);
    }

    [TestCase("convoy")]
    [TestCase("escort")]
    public void Parse_ReportsAHostilitySpawnInAColumn(string order) =>
        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHostility.Replace("\"order\": \"hunt\", \"notice\": \"Kill squad", $"\"order\": \"{order}\", \"notice\": \"Kill squad"))
            .Errors.Should().Equal("hostility 2: can't be a convoy or an escort");

    [TestCase("\"afterSeconds\": 60", "\"share\": 0.5", 4, "")]
    [TestCase("\"everySeconds\": 60", "\"share\": 0.5", 4, "")]
    [TestCase("\"objectiveGroup\": 1", "\"share\": 0.5", 4, "")]
    [TestCase("\"afterSeconds\": 60", "\"share\": 0.5", 5, "fields 4 of the 5 units it needs at difficulty 2")]
    [TestCase("\"afterSeconds\": 60", "\"share\": 0.5, \"chance\": 0.5", 4, "fields 2 of the 4 units it needs at difficulty 2")]
    [TestCase("\"objectiveGroup\": 2", "\"share\": 0.5", 2, "objectiveGroup")]
    [TestCase("\"extractionAvailable\": true", "\"share\": 0.5", 2, "extractionAvailable")]
    [TestCase("\"forceDestroyedPercent\": 90", "\"share\": 0.5", 2, "forceDestroyedPercent")]
    [TestCase("\"objectiveCompleted\": \"any\"", "\"share\": 0.5, \"optional\": true", 2, "objectiveCompleted")]
    public void Parse_TakesANeededWaveThatComesWhateverHappens(string when, string spawn, int need, string problem)
    {
        foreach (var required in new[] { "true", "false" })
        {
            var json = ForceRecipeFixtures.WithWave($"{{ \"pattern\": \"freight\", {spawn}, \"maxCopies\": 1, \"order\": \"convoy\", \"when\": {{ {when} }} }}");
            var contracts = HitTemplate("marked", "column").Replace("\"tag\": \"marked\"", $"\"tag\": \"marked\", \"need\": {need}")
                .Replace("\"label\": \"Hit\", \"required\": true", $"\"label\": \"Hit\", \"required\": {required}")
                .Replace("\"label\": \"Destroy Radar\", \"required\": false }, //1", "\"label\": \"Destroy Radar\", \"required\": true },")
                .Replace("{ \"id\": \"leave\", \"kind\": \"reach\", \"place\": \"nearExtraction\", \"label\": \"Leave\", \"required\": false }",
                    "{ \"id\": \"leave\", \"kind\": \"reach\", \"place\": \"nearExtraction\", \"label\": \"Leave\", \"required\": true }");

            var errors = ForceRecipeFixtures.Parse(json, contracts).Errors;

            if (problem == "")
                errors.Should().BeEmpty();
            else
                errors.Should().ContainSingle().Which.Should().StartWith("template 'hit': destroy objective 'mark': recipe 'column' ").And.Contain(problem);
        }
    }

    [Test]
    public void Parse_CountsNoSlotOfAHigherDifficulty()
    {
        var json = ForceRecipeFixtures.WithColumn.Replace("{ \"same\": true, \"tag\": \"marked\" }", "{ \"same\": true, \"tag\": \"marked\", \"minDifficulty\": 3 }");
        var contracts = HitTemplate("marked", "column").Replace("\"tag\": \"marked\"", "\"tag\": \"marked\", \"need\": 2");

        ForceRecipeFixtures.Parse(json, contracts).Errors.Should().ContainSingle().Which.Should().EndWith("fields 1 of the 2 units it needs at difficulty 2");
    }

    [Test]
    public void Parse_ReportsAHostilitySpawnWhoseSquadHasTags()
    {
        var json = ForceRecipeFixtures.WithHostility
            .Replace("{ \"role\": \"boss\", \"tier\": 4 }", "{ \"role\": \"boss\", \"tier\": 4, \"tag\": \"boss\" }")
            .Replace("\"pattern\": \"heavy\", \"share\": 0.8", "\"pattern\": [\"heavy\", \"boss\"], \"share\": 0.8");

        ForceRecipeFixtures.Parse(json).Errors.Should().Equal("hostility 2: can't have a tag");
    }

    [TestCase("\"tag\": \"marked\", \"need\": 2", "")]
    [TestCase("\"tag\": \"plain\"", "")]
    [TestCase("\"tag\": \"marked\", \"need\": 3", "recipe 'column' fields 2 of the 3 units it needs at difficulty 2")]
    [TestCase("\"tag\": \"crates\", \"need\": 1", "recipe 'column' has no spawn tagged 'crates' that every force fields at difficulty 2")]
    public void Parse_ChecksThatEveryColumnFieldsTheUnitsADestroyObjectiveNeeds(string mark, string error)
    {
        var contracts = HitTemplate("marked", "column").Replace("\"tag\": \"marked\"", mark);

        var errors = ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithColumn, contracts).Errors;

        if (error == "")
            errors.Should().BeEmpty();
        else
            errors.Should().Equal($"template 'hit': destroy objective 'mark': {error}");
    }

    [Test]
    public void Parse_ChecksTheUnitsAnObjectiveNeedsAtEveryDifficultyOfItsTemplate()
    {
        var json = ForceRecipeFixtures.WithColumn
            .Replace("\"pattern\": \"freight\"", "\"pattern\": [\"freight\", \"light\"]")
            .Replace("\"squadPatterns\": [", "\"squadPatterns\": [ { \"id\": \"light\", \"minDifficulty\": 4, \"slots\": [ { \"role\": \"line\", \"tag\": \"marked\" } ] },");
        var contracts = HitTemplate("marked", "column").Replace("\"tag\": \"marked\"", "\"tag\": \"marked\", \"need\": 2");

        ForceRecipeFixtures.Parse(json, contracts).Errors.Should().Equal(
            "template 'hit': destroy objective 'mark': recipe 'column' fields 1 of the 2 units it needs at difficulty 4");
    }

    [TestCase("\"forceDestroyedPercent\": 50", 1)]
    [TestCase("\"afterSeconds\": 50", 0)]
    public void Parse_CountsOnlyWavesThatComeWhateverHappensForASpareObjective(string when, int errors)
    {
        var json = ForceRecipeFixtures.WithWave($"{{ \"pattern\": \"freight\", \"share\": 0.5, \"maxCopies\": 1, \"order\": \"convoy\", \"when\": {{ {when} }} }}");
        var contracts = HitTemplate("marked", "column").Replace("\"id\": \"look\", \"kind\": \"reach\", \"place\": \"sectors\"",
            "\"id\": \"look\", \"kind\": \"spare\", \"tag\": \"plain\", \"lose\": 2");

        ForceRecipeFixtures.Parse(json, contracts).Errors.Should().HaveCount(errors);
    }

    [Test]
    public void Parse_ChecksThatEveryColumnFieldsTheUnitsASpareObjectiveNeeds()
    {
        var contracts = HitTemplate("marked", "column").Replace("\"id\": \"look\", \"kind\": \"reach\", \"place\": \"sectors\"",
            "\"id\": \"look\", \"kind\": \"spare\", \"tag\": \"plain\", \"lose\": 2");

        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithColumn, contracts).Errors.Should().Equal(
            "template 'hit': spare objective 'look': recipe 'column' fields 1 of the 2 units it needs at difficulty 2");
    }

    [Test]
    public void Parse_TakesADestroyObjectiveWhoseRecipeFieldsWhatItCounts()
    {
        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHit, HitTemplate("command")).Errors.Should().BeEmpty();
        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHit, HitTemplate(null)).Errors.Should().BeEmpty();
        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHit, HitTemplate(null, recipe: null)).Errors.Should().BeEmpty();
    }

    [TestCase("", "", "boss", "recipe 'hit' has no spawn tagged 'boss' that every force fields at difficulty 2")]
    [TestCase("\"tag\": \"command\"", "\"tag\": \"command\", \"optional\": true", "command",
        "recipe 'hit' has no spawn tagged 'command' that every force fields at difficulty 2")]
    [TestCase("\"tag\": \"command\"", "\"tag\": \"command\", \"chance\": 0.5", "command",
        "recipe 'hit' has no spawn tagged 'command' that every force fields at difficulty 2")]
    [TestCase("\"tag\": \"command\"", "\"tag\": \"command\", \"minDifficulty\": 3", "command",
        "recipe 'hit' has no spawn tagged 'command' that every force fields at difficulty 2")]
    [TestCase("\"tag\": \"command\"", "\"target\": false", null, "recipe 'hit' has no target spawn that every force fields at difficulty 2")]
    [TestCase("", "", "late", "recipe 'hit' fields what it counts only after the objective")]
    public void Parse_ReportsADestroyObjectiveWhoseRecipeDoesntFieldWhatItCounts(string entry, string bad, string? tag, string error)
    {
        var json = entry == "" ? ForceRecipeFixtures.WithHit : ForceRecipeFixtures.WithHit.Replace(entry, bad);

        var file = ForceRecipeFixtures.Parse(json, HitTemplate(tag));

        file.Errors.Should().Equal($"template 'hit': destroy objective 'mark': {error}");
        file.TemplateProblems.Select(p => p.Template.Id).Should().Equal("hit");
        file.Content.Should().NotBeNull();
    }

    [TestCase("\"afterSeconds\": 30", 1, true)]
    [TestCase("\"objectiveGroup\": 2", 1, false)]
    [TestCase("\"objectiveGroup\": 2", 2, true)]
    [TestCase("\"objectiveGroup\": 3", 2, false)]
    [TestCase("\"objectiveCompleted\": \"required\"", 2, true)]
    public void Parse_TakesATaggedWaveThatComesBeforeItsObjectiveIsDone(string when, int stage, bool accepted)
    {
        var json = ForceRecipeFixtures.WithHit.Replace("\"objectiveCompleted\": \"required\" }, \"tag\"", $"{when} }}, \"tag\"");
        var contracts = HitTemplate("late")
            .Replace("\"label\": \"Destroy Radar\", \"required\": false }, //1", "\"label\": \"Destroy Radar\", \"required\": true },")
            .Replace("\"label\": \"Hit\"", $"\"label\": \"Hit\", \"stage\": {stage}")
            .Replace("\"label\": \"Look\", \"required\": false", "\"label\": \"Look\", \"stage\": 2, \"required\": true")
            .Replace("\"label\": \"Leave\"", "\"label\": \"Leave\", \"stage\": 3");

        var errors = ForceRecipeFixtures.Parse(json, contracts).Errors;

        if (accepted)
            errors.Should().BeEmpty();
        else
            errors.Should().Equal("template 'hit': destroy objective 'mark': recipe 'hit' fields what it counts only after the objective");
    }

    [Test]
    public void Parse_ChecksTheTypesRecipesForADestroyObjectiveWithoutForcesOrARecipeOfItsOwn() =>
        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHit, HitTemplate("command", recipe: null)).Errors.Should().Equal(
            "template 'hit': destroy objective 'mark': recipe 'garrison' has no spawn tagged 'command' that every force fields at difficulty 2",
            "template 'hit': destroy objective 'mark': recipe 'endless-waves' has no spawn tagged 'command' that every force fields at difficulty 2");

    // A template with a destroy objective of the tag and the recipe, both optional.
    private static string HitTemplate(string? tag, string? recipe = "hit") => ContractFixtures.Json.Replace("\"templates\": [", $$"""
        "templates": [
            {
              "id": "hit", "name": "Hit", "mission": "CA_TownTurmoil", "map": "Small Town", "type": "strike",{{(recipe == null ? "" : $" \"recipe\": \"{recipe}\",")}}
              "native": "industrial", "employers": ["broker"], "targets": ["haven"],
              "objectives": [
                { "id": "Obj_Radar", "label": "Destroy Radar", "required": false }, //1
                { "id": "mark", "kind": "destroy", "label": "Hit", "required": true{{(tag == null ? "" : $", \"tag\": \"{tag}\"")}} },
                { "id": "look", "kind": "reach", "place": "sectors", "label": "Look", "required": false },
                { "id": "leave", "kind": "reach", "place": "nearExtraction", "label": "Leave", "required": false }
              ],
              "difficulty": { "min": 2, "max": 5 }, "days": 2, "basePay": 3000
            },
        """);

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
        var contracts = ContractFixtures.Shipped().Content!;
        var file = ForceRecipeFixtures.Shipped(contracts);
        // A recipe for allies' contracts is fielded only by the templates that name it.
        int Lowest(ForceRecipe recipe) => recipe.Id == "front-attack" ? contracts.Templates.Where(t => t.Recipe == recipe.Id).Min(t => t.Difficulty.Min) : 1;

        file.Errors.Should().BeEmpty();
        file.Content!.Recipes.Select(r => r.Id).Should().BeEquivalentTo("garrison", "dug-in", "picketed", "hunters", "counterattack", "last-ring", "rolling",
            "drops", "pit", "assassination", "assassination-visit", "assassination-leader", "assassination-elite", "convoy", "ambush", "endless-waves", "waves", "siege-guns", "landings", "road-block", "gauntlet", "cut-off", "relay", "crossroads", "overrun", "gate", "marks", "front-attack", "front-defence", "duel-1", "duel-2", "duel-3", "duel-4");
        file.Content.Difficulty.Should().HaveCount(10);
        var generator = new ForceGenerator(file.Content);
        foreach (var faction in FactionFixtures.ShippedFactions().Where(f => f.Units.Count > 0))
        foreach (var recipe in file.Content.Recipes.Where(r => (r.Id != "convoy" || faction.FieldsVariants) && (r.Id != "siege-guns" || faction.Units.Any(u => u.Roles.Contains("gun")))))
        foreach (var difficulty in Enumerable.Range(1, 10).Where(d => d >= Lowest(recipe)))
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
