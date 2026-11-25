using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Variants;

namespace MercHavoc.Tests.Contracts;

public class ForceFileTests
{
    [Test]
    public void Parse_ReadsSquadsAndForces()
    {
        var file = ForceFixtures.Parse();

        file.Errors.Should().BeEmpty();
        var content = file.Content!;
        content.Squad("industrial-crew")!.Groups.Should().Equal("Industrial_Defense_Lifter", "Industrial_Defense_Rivet");
        var garrison = content.Force("haven-garrison")!;
        garrison.Should().BeEquivalentTo(new { Faction = "haven", Ambient = false });
        garrison.Start.Should().ContainSingle().Which.Should().BeEquivalentTo(new SpawnDefinition(
            "haven-patrol", new IntRange(1, 4), ForcePlacement.Sectors, ForceOrder.Defend, null, Target: true));
        garrison.Reinforcements[0].Should().BeEquivalentTo(new ReinforcementDefinition(
            new SpawnDefinition("haven-heavy", new IntRange(1, 1), new ForcePlacement(ForcePlacementKind.NearObjective, "Obj_Radar"), ForceOrder.Hunt, null),
            new ForceTrigger(ForceTriggerKind.ObjectiveCompleted, Objective: "Obj_Radar"), 1, 0, "Heavy unit inbound."));
        garrison.Reinforcements[1].Should().BeEquivalentTo(new { When = new ForceTrigger(ForceTriggerKind.AfterSeconds, 120), Times = 1, DelaySeconds = 5 });
        var waves = content.Force("industrial-waves")!;
        waves.Start[0].Respawn.Should().Be(new ForceRespawn(null, 30));
        waves.Reinforcements[0].Should().BeEquivalentTo(new { When = new ForceTrigger(ForceTriggerKind.EverySeconds, 90), Times = (int?)null });
        content.Force("industrial-patrol")!.Ambient.Should().BeTrue();
    }

    [TestCase("\"squad\": \"haven-heavy\"", "\"squad\": \"haven-boss\"", "force 'haven-garrison': unknown squad 'haven-boss'")]
    [TestCase("\"faction\": \"haven\", \"groups\": [\"Haven_Defense_Constable\"]", "\"faction\": \"pirates\", \"groups\": [\"Haven_Defense_Constable\"]",
        "squad 'haven-patrol': unknown faction 'pirates'")]
    [TestCase("\"squad\": \"haven-heavy\"", "\"squad\": \"industrial-crew\"", "force 'haven-garrison': mixes the factions")]
    [TestCase("\"groups\": [\"Haven_Reinforcement_Peacekeeper\"]", "\"groups\": []", "squad 'haven-heavy': needs unit group names")]
    [TestCase("\"groups\": [\"Haven_Reinforcement_Peacekeeper\"]", "\"groups\": [null]", "squad 'haven-heavy': needs unit group names")]
    [TestCase("{ \"id\": \"haven-heavy\"", "{ \"id\": \"haven-patrol\"", "squad id 'haven-patrol' is used twice")]
    [TestCase("\"id\": \"industrial-patrol\"", "\"id\": \"industrial-waves\"", "force id 'industrial-waves' is used twice")]
    [TestCase("Heavy unit inbound.", "{boss} inbound.", "force 'haven-garrison': reinforcement 1: notice: unknown placeholder {boss}")]
    public void Parse_ReportsBrokenReferencesInTheFile(string from, string to, string error)
    {
        var file = ForceFixtures.Parse(ForceFixtures.Json.Replace(from, to));

        file.Content.Should().BeNull();
        file.Errors.Should().Contain(e => e.StartsWith(error));
    }

    [TestCase("\"Haven_Defense_Constable\"", "\"variant:no-such\"", "squad 'haven-patrol' of force 'haven-garrison': unknown variant 'no-such'")]
    [TestCase("\"squads\": [", "\"squads\": [ { \"id\": \"spare\", \"faction\": \"haven\", \"groups\": [\"variant:no-such\"] },",
        "squad 'spare': unknown variant 'no-such'")]
    [TestCase("\"Industrial_Defense_Rivet\"", "\"variant:badger-g2\"",
        "force 'industrial-patrol': squad 'industrial-crew' fields variants, so the force can't be ambient")]
    public void Parse_ReportsVariantsAForceCantField(string from, string to, string error)
    {
        var file = ForceFixtures.Parse(ForceFixtures.Json.Replace(from, to));

        file.Content.Should().BeNull();
        file.Errors.Should().Equal(error);
    }

    [Test]
    public void Parse_TakesVariantsInOtherForces()
    {
        var file = ForceFixtures.Parse(ForceFixtures.Json.Replace("\"Haven_Defense_Constable\"", "\"variant:Badger-G2\""));

        file.Errors.Should().BeEmpty();
        file.Content!.Squad("haven-patrol")!.Variants.Should().Equal("Badger-G2");
    }

    [Test]
    public void Parse_MakesStartSpawnsThatDontRespawnTargetsByDefault()
    {
        var content = ForceFixtures.Content();

        content.Force("haven-garrison")!.Start[0].Target.Should().BeTrue();
        content.Force("haven-garrison")!.Reinforcements.Should().OnlyContain(r => !r.Spawn.Target);
        content.Force("industrial-waves")!.Start[0].Target.Should().BeFalse();
    }

    [Test]
    public void Parse_ReadsTheTargetFlag()
    {
        var json = ForceFixtures.Json
            .Replace("\"count\": { \"min\": 1, \"max\": 4 }", "\"count\": { \"min\": 1, \"max\": 4 }, \"target\": false")
            .Replace("\"delaySeconds\": 5", "\"delaySeconds\": 5, \"target\": true");

        var garrison = ForceFixtures.Parse(json).Content!.Force("haven-garrison")!;

        garrison.Start[0].Target.Should().BeFalse();
        garrison.Reinforcements[1].Spawn.Target.Should().BeTrue();
    }

    [Test]
    public void Parse_ReadsTheEntry_GroundByDefault()
    {
        var garrison = ForceFixtures.Parse(ForceFixtures.Json.Replace("\"order\": \"hunt\"", "\"order\": \"hunt\", \"entry\": \"pod\""))
            .Content!.Force("haven-garrison")!;

        garrison.Reinforcements[0].Spawn.Entry.Should().Be(ForceEntry.Pod);
        garrison.Start[0].Entry.Should().Be(ForceEntry.Ground);
    }

    [Test]
    public void Parse_AcceptsARespawningSpawnThatIsntATarget()
    {
        var file = ForceFixtures.Parse(ForceFixtures.Json.Replace("\"count\": { \"min\": 1, \"max\": 4 }",
            "\"count\": { \"min\": 1, \"max\": 4 }, \"target\": false, \"respawn\": { \"times\": 2, \"delaySeconds\": 30 }"));

        file.Errors.Should().BeEmpty();
        file.Content!.Force("haven-garrison")!.Start[0].Target.Should().BeFalse();
    }

    [TestCase("\"haven-garrison\", \"industrial-waves\"","\"haven-guard\", \"industrial-waves\"", "template 'gateway-raid': unknown force 'haven-guard'")]
    [TestCase("\"basePay\": 2000", "\"basePay\": 2000, \"forces\": [\"haven-garrison\"]",
        "template 'town-sweep': force 'haven-garrison' fields faction 'haven', which isn't one of its targets")]
    [TestCase("\"basePay\": 2000", "\"basePay\": 2000, \"forces\": [\"haven-garrison\"]",
        "template 'town-sweep': force 'haven-garrison' names objective 'Obj_Radar', which it doesn't have")]
    [TestCase("\"label\": \"Destroy Radar\", \"required\": true", "\"kind\": \"survive\", \"label\": \"Hold out\", \"required\": true, \"seconds\": 60",
        "template 'gateway-raid': force 'haven-garrison' spawns near objective 'Obj_Radar', a survive objective, which has no place")]
    public void Parse_ReportsBrokenReferencesFromTheTemplates(string from, string to, string error)
    {
        var file = ForceFixtures.Parse(contracts: ContractFixtures.Json.Replace(from, to));

        file.Content.Should().NotBeNull();
        file.FileErrors.Should().BeEmpty();
        file.Errors.Should().Contain(error);
        file.TemplateProblems.Should().Contain(p => p.ToString() == error && p.Located == $"{p.Template.Source}: {error}")
            .And.OnlyContain(p => p.Template.Source.StartsWith("templates.json:"));
    }

    [TestCase("{ \"afterSeconds\": 120 }", "{ \"afterSeconds\": 120, \"enemiesAtMost\": 2 }", "when needs exactly one of")]
    [TestCase("{ \"afterSeconds\": 120 }", "{ \"unitHealthBelowPercent\": 150 }", "when unitHealthBelowPercent has an invalid value")]
    [TestCase("\"delaySeconds\": 5", "\"delaySeconds\": 5, \"times\": \"forever\"", "when afterSeconds can happen only once, so times must be 1")]
    [TestCase("\"delaySeconds\": 5", "\"delaySeconds\": 5, \"times\": 0", "times must be at least 1 or \"forever\"")]
    [TestCase("\"at\": \"nearObjective:Obj_Radar\"", "\"at\": \"nearObjective\"", "unknown at 'nearObjective'")]
    [TestCase("\"order\": \"hunt\"", "\"order\": \"flank\"", "unknown order 'flank'")]
    [TestCase("\"order\": \"hunt\"", "\"order\": \"hunt\", \"entry\": \"parachute\"", "unknown entry 'parachute'")]
    [TestCase("\"delaySeconds\": 5", "\"delaySeconds\": -5", "delaySeconds can't be negative")]
    [TestCase("\"order\": \"hunt\"", "\"order\": \"hunt\", \"respawn\": { \"delaySeconds\": -1 }", "respawn.delaySeconds can't be negative")]
    [TestCase("{ \"afterSeconds\": 120 }", "{ \"everySeconds\": 0 }", "when everySeconds has an invalid value")]
    [TestCase("\"count\": { \"min\": 1, \"max\": 4 }", "\"count\": { \"min\": 3, \"max\": 2 }", "count must be at least 1")]
    [TestCase("\"count\": { \"min\": 1, \"max\": 4 }", "\"count\": { \"min\": 1, \"max\": 4 }, \"target\": true, \"respawn\": { \"delaySeconds\": 30 }",
        "start 1: a spawn that respawns can't be a target")]
    public void Parse_ChecksSpawnsAndTriggers(string from, string to, string error)
    {
        var file = ForceFixtures.Parse(ForceFixtures.Json.Replace(from, to));

        file.Content.Should().BeNull();
        file.Errors.Should().Contain(e => e.StartsWith("force 'haven-garrison': ") && e.Contains(error));
    }

    [Test]
    public void Parse_ReadsTheGuardAndPatrolOrdersAndTheObjectivesPlacement()
    {
        var guard = ForceFixtures.Parse(ForceFixtures.Json.Replace("\"order\": \"hunt\"", "\"order\": \"guard\""));
        var patrol = ForceFixtures.Parse(ForceFixtures.Json.Replace("\"at\": \"nearObjective:Obj_Radar\", \"order\": \"hunt\"",
            "\"at\": \"objectives\", \"order\": \"patrol\""));

        guard.Content!.Force("haven-garrison")!.Reinforcements[0].Spawn.Order.Should().Be(ForceOrder.Guard);
        patrol.Errors.Should().BeEmpty();
        patrol.Content!.Force("haven-garrison")!.Reinforcements[0].Spawn.Should().BeEquivalentTo(new
            { Order = ForceOrder.Patrol, At = new ForcePlacement(ForcePlacementKind.Objectives) });
    }

    [TestCase("assault", ForceOrder.Assault)]
    [TestCase("hold", ForceOrder.Hold)]
    public void Parse_ReadsAnOrder(string order, ForceOrder expected)
    {
        var file = ForceFixtures.Parse(ForceFixtures.Json.Replace("\"hunt\"", $"\"{order}\""));

        file.Content!.Force("haven-garrison")!.Reinforcements[0].Spawn.Order.Should().Be(expected);
    }

    [Test]
    public void Parse_RequiresFiniteForcesForAProtectObjectiveUntilCleared()
    {
        var contracts = ContractFixtures.Json.Replace("""{ "id": "Obj_Turrets", "label": "Destroy Turret", "required": true }""",
            """
            { "id": "Obj_Turrets", "label": "Destroy Turret", "required": true },
            { "id": "depot", "kind": "protect", "label": "Protect the depot", "required": false, "sites": 1, "until": "cleared" }
            """);

        var file = ForceFixtures.Parse(contracts: contracts);

        file.Errors.Should().HaveCount(2)
            .And.OnlyContain(e => e.StartsWith("template 'gateway-raid': protect objective 'depot': force 'industrial-") && e.Contains("finite"));
    }

    [TestCase("{ \"objectiveCompleted\": \"Obj_Radar\" }", "{ \"objectiveCompleted\": \"required\" }")]
    [TestCase("{ \"objectiveCompleted\": \"Obj_Radar\" }", "{ \"objectiveFailed\": \"depot\" }")]
    [TestCase("{ \"afterSeconds\": 120 }", "{ \"extractionAvailable\": true }")]
    [TestCase("{ \"afterSeconds\": 120 }", "{ \"objectiveGroup\": 2 }")]
    public void Parse_RejectsReinforcementsThatWaitOnARequiredProtectObjectiveUntilCleared(string from, string to)
    {
        var contracts = ContractFixtures.Json
            .Replace("""{ "id": "Obj_Turrets", "label": "Destroy Turret", "required": true }""",
                """{ "id": "depot", "kind": "protect", "label": "Protect the depot", "required": true, "sites": 1, "until": "cleared" }""")
            .Replace("\"forces\": [\"haven-garrison\", \"industrial-waves\", \"industrial-patrol\"]", "\"forces\": [\"haven-garrison\"]");

        ForceFixtures.Parse(contracts: contracts).Errors.Should().ContainSingle()
            .Which.Should().Be("template 'gateway-raid': protect objective 'depot': no force for target faction 'industrial'");

        var file = ForceFixtures.Parse(ForceFixtures.Json.Replace(from, to), contracts);

        file.Errors.Should().HaveCount(2).And.Contain(e => e.StartsWith("template 'gateway-raid': protect objective 'depot': force 'haven-garrison' reinforcement"));
    }

    [Test]
    public void Parse_AcceptsReinforcementsWaitingOnObjectivesUnderABonusProtectObjectiveUntilCleared()
    {
        var contracts = ContractFixtures.Json
            .Replace("""{ "id": "Obj_Turrets", "label": "Destroy Turret", "required": true }""",
                """{ "id": "depot", "kind": "protect", "label": "Protect the depot", "required": false, "sites": 1, "until": "cleared" }""")
            .Replace("\"forces\": [\"haven-garrison\", \"industrial-waves\", \"industrial-patrol\"]", "\"forces\": [\"haven-garrison\"]")
            .Replace("\"targets\": [\"industrial\", \"haven\"],", "\"targets\": [\"haven\"],");

        var file = ForceFixtures.Parse(ForceFixtures.Json.Replace("{ \"objectiveCompleted\": \"Obj_Radar\" }", "{ \"objectiveCompleted\": \"required\" }"), contracts);

        file.Errors.Should().BeEmpty();
    }

    [Test]
    public void Parse_RejectsUnknownFieldsAndOtherSchemaVersions()
    {
        ForceFixtures.Parse(ForceFixtures.Json.Replace("\"ambient\"", "\"ambiant\"")).Errors.Should().ContainSingle().Which.Should().Contain("ambiant");
        ForceFixtures.Parse("""{ "schemaVersion": 2 }""").Errors.Should().ContainSingle(e => e.Contains("schemaVersion"));
        ForceFixtures.Parse("{ nope").Errors.Should().ContainSingle();
    }

    [Test]
    public void ShippedFile_ParsesAgainstTheShippedContracts()
    {
        var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content");
        var contracts = ContractFixtures.Shipped();

        var file = ForceFile.Parse(File.ReadAllText(Path.Combine(folder, "forces.json")), contracts.Content!,
            VariantFixtures.ShippedBook().All.Select(v => v.Id).ToList());

        file.Errors.Should().BeEmpty();
        file.Content!.Forces.Should().NotBeEmpty();
    }

    [Test]
    public void Parse_ReadsSpawnTagsThatDestroyObjectivesCount()
    {
        var file = ForceFixtures.Parse(
            ForceFixtures.Json.Replace("\"count\": { \"min\": 1, \"max\": 4 }", "\"count\": { \"min\": 1, \"max\": 4 }, \"tag\": \"target-squad\""),
            ContractFixtures.WithDestroy.Replace("foreman\", \"required\": true }", "foreman\", \"required\": true, \"tag\": \"target-squad\" }"));

        file.Errors.Should().BeEmpty();
        file.Content!.Force("haven-garrison")!.Start[0].Tag.Should().Be("target-squad");
    }

    [Test]
    public void Parse_ReadsConvoyAndEscortOrdersWithTheirSpeed()
    {
        var json = ForceFixtures.Json
            .Replace("\"count\": { \"min\": 1, \"max\": 4 }", "\"count\": { \"min\": 1, \"max\": 4 }, \"order\": \"convoy\", \"speed\": 0.8")
            .Replace("\"delaySeconds\": 5", "\"delaySeconds\": 5, \"order\": \"escort\", \"speed\": 2");

        var file = ForceFixtures.Parse(json);

        file.Errors.Should().BeEmpty();
        var garrison = file.Content!.Force("haven-garrison")!;
        garrison.Start[0].Should().BeEquivalentTo(new { Order = ForceOrder.Convoy, Speed = 0.8 });
        garrison.Reinforcements[1].Spawn.Should().BeEquivalentTo(new { Order = ForceOrder.Escort, Speed = 2.0 });
        garrison.Reinforcements[0].Spawn.Speed.Should().Be(1);
        file.Content.Resolve(garrison, 1, ["Obj_Radar"], SeededRandom.From("x"))!.Start[0].Speed.Should().Be(0.8);
    }

    [Test]
    public void Parse_ReadsColumnsAndTheirReactionsToContact()
    {
        var json = ForceFixtures.Json
            .Replace("\"count\": { \"min\": 1, \"max\": 4 }",
                "\"count\": { \"min\": 1, \"max\": 4 }, \"order\": \"convoy\", \"speed\": 0.25, \"column\": \"first\", \"onContact\": { \"speed\": 1.5, \"split\": { \"fromDifficulty\": 5 } }")
            .Replace("\"delaySeconds\": 5", "\"delaySeconds\": 5, \"order\": \"escort\", \"column\": \"first\", \"onContact\": { \"hunt\": 0.5 }");

        var file = ForceFixtures.Parse(json);

        file.Errors.Should().BeEmpty();
        var garrison = file.Content!.Force("haven-garrison")!;
        var force = file.Content.Resolve(garrison, 1, ["Obj_Radar"], SeededRandom.From("x"))!;
        var spawns = force.Start.Concat(force.Reinforcements.Select(r => r.Spawn)).ToList();
        spawns.Select(s => s.OnContact).Should().Equal(new ContactReaction(1.5, 5), null, new ContactReaction(Hunt: 0.5));
        spawns.Select(s => s.Column).Should().Equal("first", null, "first");
    }

    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"at\": \"waveArea\"", "start 1: a convoy or escort spawn enters at its route's start, so it has no at")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"speed\": 0", "start 1: speed must be above 0 and at most 2")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"hunt\"", "reinforcement 2: an escort spawn needs a convoy spawn of its column in its force")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"column\": \"rear\"", "reinforcement 2: an escort spawn needs a convoy spawn of its column in its force")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"column\": \"\"", "start 1: column can't be empty")]
    [TestCase("\"order\": \"escort\"", "\"order\": \"hunt\", \"column\": \"rear\"", "reinforcement 2: column is only for convoy and escort spawns")]
    [TestCase("\"order\": \"escort\"", "\"order\": \"hunt\", \"onContact\": { \"speed\": 1.5 }", "reinforcement 2: onContact is only for convoy and escort spawns")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"onContact\": { }", "start 1: onContact needs speed, split or hunt")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"onContact\": { \"speed\": 0 }", "start 1: onContact speed must be above 0 and, times the spawn's speed, at most 2")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"speed\": 1.5, \"onContact\": { \"speed\": 1.5 }", "start 1: onContact speed must be above 0 and, times the spawn's speed, at most 2")]
    [TestCase("\"order\": \"escort\"", "\"order\": \"escort\", \"onContact\": { \"split\": { } }", "reinforcement 2: onContact split is only for convoy spawns")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"onContact\": { \"split\": { \"fromDifficulty\": 11 } }", "start 1: onContact split fromDifficulty must be from 1 to 10")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"onContact\": { \"hunt\": 0.5 }", "start 1: onContact hunt is only for escort spawns")]
    [TestCase("\"order\": \"convoy\"", "\"order\": \"convoy\", \"onContact\": { \"split\": { \"fromDifficulty\": 0 } }", "start 1: onContact split fromDifficulty must be from 1 to 10")]
    [TestCase("\"order\": \"escort\"", "\"order\": \"escort\", \"onContact\": { \"hunt\": 0 }", "reinforcement 2: onContact hunt must be above 0 and at most 1")]
    [TestCase("\"order\": \"escort\"", "\"order\": \"escort\", \"onContact\": { \"hunt\": 1.1 }", "reinforcement 2: onContact hunt must be above 0 and at most 1")]
    [TestCase("\"order\": \"escort\"", "\"order\": \"hunt\", \"speed\": 1.2", "reinforcement 2: speed is only for convoy and escort spawns")]
    public void Parse_ChecksConvoyAndEscortSpawns(string from, string to, string error)
    {
        var json = ForceFixtures.Json
            .Replace("\"count\": { \"min\": 1, \"max\": 4 }", "\"count\": { \"min\": 1, \"max\": 4 }, \"order\": \"convoy\"")
            .Replace("\"delaySeconds\": 5", "\"delaySeconds\": 5, \"order\": \"escort\"");

        var file = ForceFixtures.Parse(json.Replace(from, to));

        file.Content.Should().BeNull();
        file.Errors.Should().Contain($"force 'haven-garrison': {error}");
    }

    [TestCase("\"recipe\": \"hit\",", true)]
    [TestCase("\"recipe\": \"none\",", false)]
    public void Parse_LeavesTheTargetsWithoutAForceToTheTemplatesRecipe(string recipe, bool accepted)
    {
        var contracts = ContractFixtures.WithDestroy
            .Replace("\"targets\": [\"haven\"]", "\"targets\": [\"haven\", \"industrial\"]")
            .Replace("\"type\": \"assassination\",", $"\"type\": \"assassination\", {recipe}");

        var errors = ForceFixtures.Parse(contracts: contracts).Errors;

        if (accepted)
            errors.Should().BeEmpty();
        else
            errors.Should().Equal("template 'foreman-hit': destroy objective 'mark': no force for target faction 'industrial'");
    }

    [TestCase(2, "\"count\": 2", "")]
    [TestCase(3, "\"count\": 2", "force 'haven-garrison' fields 2 of the 3 units it needs at difficulty 1")]
    public void Parse_ChecksThatAForceFieldsTheUnitsADestroyObjectiveNeeds(int need, string count, string error)
    {
        var contracts = ContractFixtures.WithDestroy.Replace("foreman\", \"required\": true }",
            $"foreman\", \"required\": true, \"tag\": \"marked\", \"need\": {need} }}");
        var forces = ForceFixtures.Json.Replace("\"count\": { \"min\": 1, \"max\": 4 }", $"{count}, \"tag\": \"marked\"");

        var errors = ForceFixtures.Parse(forces, contracts).Errors;

        if (error == "")
            errors.Should().BeEmpty();
        else
            errors.Should().Equal($"template 'foreman-hit': destroy objective 'mark': {error}");
    }

    [TestCase("{ \"afterSeconds\": 120 }", 2, "")]
    [TestCase("{ \"everySeconds\": 120 }", 2, "")]
    [TestCase("{ \"objectiveGroup\": 1 }", 2, "")]
    [TestCase("{ \"afterSeconds\": 120 }", 3, "fields 2 of the 3 units it needs at difficulty 1")]
    [TestCase("{ \"objectiveGroup\": 2 }", 1, "objectiveGroup")]
    [TestCase("{ \"extractionAvailable\": true }", 1, "extractionAvailable")]
    [TestCase("{ \"forceDestroyedPercent\": 90 }", 1, "forceDestroyedPercent")]
    [TestCase("{ \"squadmateLost\": true }", 1, "squadmateLost")]
    [TestCase("{ \"unitHealthBelowPercent\": 20 }", 1, "unitHealthBelowPercent")]
    [TestCase("{ \"objectiveFailed\": \"any\" }", 1, "objectiveFailed")]
    [TestCase("{ \"enemiesAtMost\": 2 }", 1, "enemiesAtMost")]
    [TestCase("{ \"contact\": true }", 1, "contact")]
    public void Parse_TakesANeededWaveThatComesWhateverHappens(string when, int need, string problem)
    {
        var contracts = ContractFixtures.WithDestroy.Replace("foreman\", \"required\": true }",
            $"foreman\", \"required\": true, \"tag\": \"marked\", \"need\": {need} }}");
        var forces = ForceFixtures.Json
            .Replace("\"count\": { \"min\": 1, \"max\": 4 }", "\"tag\": \"marked\"")
            .Replace("\"when\": { \"afterSeconds\": 120 }", $"\"tag\": \"marked\", \"when\": {when}");

        var errors = ForceFixtures.Parse(forces, contracts).Errors;

        if (problem == "")
            errors.Should().BeEmpty();
        else
            errors.Should().ContainSingle().Which.Should().StartWith("template 'foreman-hit': destroy objective 'mark': force 'haven-garrison' ").And.Contain(problem);
    }

    [TestCase("\"tag\": \"marked\"", "fields 0 of the 1 units it needs at difficulty 1")]
    [TestCase("\"tag\": \"marked\", \"need\": 1", "fields 0 of the 1 units it needs at difficulty 1")]
    public void Parse_ReportsASpawnThatCanComeToNoCopies(string mark, string error)
    {
        var contracts = ContractFixtures.WithDestroy.Replace("foreman\", \"required\": true }", $"foreman\", \"required\": true, {mark} }}");
        var forces = ForceFixtures.Json.Replace("\"count\": { \"min\": 1, \"max\": 4 }", "\"count\": { \"min\": 0, \"max\": 9 }, \"tag\": \"marked\"");

        ForceFixtures.Parse(forces, contracts).Errors.Should().Equal($"template 'foreman-hit': destroy objective 'mark': force 'haven-garrison' {error}");
    }

    [Test]
    public void Parse_CountsNoSpawnForANeedThatComesToACopyOnlyByChance()
    {
        var contracts = ContractFixtures.WithDestroy
            .Replace("foreman\", \"required\": true }", "foreman\", \"required\": true, \"tag\": \"marked\", \"need\": 2 }")
            .Replace("\"difficulty\": { \"min\": 1, \"max\": 2 }, \"days\": 2, \"basePay\": 3000", "\"difficulty\": { \"min\": 3, \"max\": 8 }, \"days\": 2, \"basePay\": 3000");
        var forces = ForceFixtures.Json.Replace("\"count\": { \"min\": 1, \"max\": 4 }", "\"count\": { \"min\": 1, \"max\": 4 }, \"tag\": \"marked\"");

        ForceFixtures.Parse(forces, contracts).Errors.Should().ContainSingle().Which.Should().EndWith("fields 1 of the 2 units it needs at difficulty 3");
    }

    [Test]
    public void Parse_CountsNoSpawnForANeedThatNamesAnObjective()
    {
        var contracts = ContractFixtures.WithDestroy.Replace("foreman\", \"required\": true }",
            "foreman\", \"required\": true, \"tag\": \"marked\", \"need\": 1 }");
        var forces = ForceFixtures.Json.Replace("\"count\": { \"min\": 1, \"max\": 4 }", "\"at\": \"nearObjective:Obj_Radar\", \"tag\": \"marked\"");

        ForceFixtures.Parse(forces, contracts).Errors.Should().ContainSingle().Which.Should().EndWith("fields 0 of the 1 units it needs at difficulty 1");
    }

    [Test]
    public void Parse_LetsACountOfAllTakeWavesThatMayNeverCome()
    {
        var contracts = ContractFixtures.WithDestroy.Replace("foreman\", \"required\": true }", "foreman\", \"required\": true, \"tag\": \"marked\" }");
        var forces = ForceFixtures.Json.Replace("\"when\": { \"afterSeconds\": 120 }", "\"tag\": \"marked\", \"when\": { \"enemiesAtMost\": 2 }");

        ForceFixtures.Parse(forces, contracts).Errors.Should().BeEmpty();
    }

    [TestCase("foreman\", \"required\": true }", "foreman\", \"required\": true, \"tag\": \"target-squad\" }", "", "",
        "template 'foreman-hit': destroy objective 'mark': force 'haven-garrison' has no spawn tagged 'target-squad'")]
    [TestCase("", "", "\"count\": { \"min\": 1, \"max\": 4 }", "\"count\": 1, \"target\": false",
        "template 'foreman-hit': destroy objective 'mark': force 'haven-garrison' has no target spawn")]
    [TestCase("\"targets\": [\"haven\"]", "\"targets\": [\"haven\", \"industrial\"]", "", "",
        "template 'foreman-hit': destroy objective 'mark': no force for target faction 'industrial'")]
    [TestCase("", "", "\"respawn\": { \"times\": \"forever\", \"delaySeconds\": 30 }",
        "\"respawn\": { \"times\": \"forever\", \"delaySeconds\": 30 }, \"tag\": \"waves\"",
        "force 'industrial-waves': start 1: a spawn that respawns can't have a tag")]
    [TestCase("", "", "\"delaySeconds\": 5", "\"delaySeconds\": 5, \"tag\": \"\"", "force 'haven-garrison': reinforcement 2: tag can't be empty")]
    public void Parse_ReportsTagsThatDestroyObjectivesCantCount(string contractsFrom, string contractsTo, string forcesFrom, string forcesTo, string error)
    {
        var contracts = contractsFrom == "" ? ContractFixtures.WithDestroy : ContractFixtures.WithDestroy.Replace(contractsFrom, contractsTo);
        var forces = forcesFrom == "" ? ForceFixtures.Json : ForceFixtures.Json.Replace(forcesFrom, forcesTo);

        var file = ForceFixtures.Parse(forces, contracts);

        file.Errors.Should().Contain(error);
    }
}