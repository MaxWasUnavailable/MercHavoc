using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class StagedContractTests
{
    private const string Objectives = """
        { "id": "Obj_Radar", "label": "Destroy Radar", "required": true },
        { "id": "Obj_SAM", "label": "Destroy SAM", "required": true, "stage": 2 },
        { "id": "Obj_Cargo", "label": "Destroy Cargo", "required": false, "stage": 2 },
        { "id": "taps", "kind": "work", "sites": 3, "label": "Cut the line", "prompt": "Cut at {map}", "seconds": 4, "place": "sectors", "required": true },
        { "id": "out", "kind": "reach", "label": "Get out", "place": "nearExtraction", "within": 120, "required": true, "stage": 3, "notice": "Leave {map} now." },
        { "id": "look", "kind": "reach", "label": "Look around", "place": "waveArea", "required": false, "stage": 3 }
        """;

    private static string Json(string objectives = Objectives) => ContractFixtures.Json.Replace("\"templates\": [", $$"""
        "templates": [
            {
              "id": "burn-and-run", "name": "Burn and run", "mission": "CA_TownTurmoil", "region": "Canyons", "map": "Small Town", "type": "installations",
              "native": "industrial", "employers": ["militia"], "targets": ["industrial"],
              "objectives": [ {{objectives}} ],
              "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 2500
            },
        """);

    [Test]
    public void Parse_ReadsStagesNoticesAndTheirParameters()
    {
        var file = ContractFixtures.Parse(Json());

        file.Errors.Should().BeEmpty();
        var template = file.Content!.Template("burn-and-run")!;
        template.IsStaged.Should().BeTrue();
        file.Content.Template("town-sweep")!.IsStaged.Should().BeFalse();
        template.Objectives.Select(o => o.Stage).Should().Equal(1, 2, 2, 1, 3, 3);
        template.Objectives[3].Spec.Should().Be(ObjectiveSpec.Work(ForcePlacement.Sectors, 3, 4, "Cut at {map}"));
        template.Objectives[4].Spec.Should().Be(ObjectiveSpec.Reach(new ForcePlacement(ForcePlacementKind.NearExtraction)) with { Within = 120 });
        template.Objectives[4].Notice.Should().Be("Leave {map} now.");
    }

    [TestCase("\"required\": false, \"stage\": 2", "\"required\": false, \"stage\": 0", "'Obj_Cargo'", "1 to 4")]
    [TestCase("\"required\": false, \"stage\": 3", "\"required\": false, \"stage\": 5", "'look'", "1 to 4")]
    [TestCase("\"required\": true, \"stage\": 2", "\"required\": false, \"stage\": 2", "stage 2", "required")]
    [TestCase("\"sites\": 3", "\"sites\": 5", "'taps'", "sites")]
    [TestCase("\"seconds\": 4", "\"seconds\": -1", "'taps'", "seconds")]
    [TestCase("\"prompt\": \"Cut at {map}\"", "\"prompt\": \"Cut {goods}\"", "'taps'", "{goods}")]
    [TestCase("\"Leave {map} now.\"", "\"{objective}\"", "'out'", "{objective}")]
    [TestCase("\"label\": \"Destroy SAM\"", "\"label\": \"Destroy SAM\", \"within\": 60", "'Obj_SAM'", "within")]
    [TestCase("\"within\": 120", "\"within\": 0", "'out'", "within")]
    [TestCase("\"within\": 120", "\"clear\": true", "'out'", "seconds")]
    [TestCase("\"within\": 120", "\"within\": 120, \"seconds\": 120", "'out'", "more than the 120")]
    [TestCase("\"seconds\": 4", "\"seconds\": 4, \"within\": 12", "'taps'", "more than the 12")]

    [TestCase("\"label\": \"Destroy Radar\"", "\"label\": \"Destroy Radar\", \"notice\": \"Go.\"", "'Obj_Radar'", "notice")]
    [TestCase("\"place\": \"sectors\"", "\"place\": \"nearObjective:out\"", "'taps'", "later stage")]
    public void Parse_ReportsBadStagesAndParameters(string from, string to, string entry, string problem)
    {
        Objectives.Should().Contain(from);

        var file = ContractFixtures.Parse(Json(Objectives.Replace(from, to)));

        file.Errors.Should().ContainSingle().Which.Should().Contain("burn-and-run").And.Contain(entry).And.Contain(problem);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Parse_ReportsAProtectInALastStageWithoutARequiredObjective(bool required)
    {
        var json = Json(Objectives
            .Replace("\"within\": 120, \"required\": true", $"\"within\": 120, \"required\": {(required ? "true" : "false")}")
            .Replace("\"kind\": \"reach\", \"label\": \"Look around\", \"place\": \"waveArea\"", "\"kind\": \"protect\", \"label\": \"Look after\", \"sites\": 1, \"until\": 60"));

        var errors = ContractFixtures.Parse(json).Errors;

        if (required)
            errors.Should().BeEmpty();
        else
            errors.Should().ContainSingle().Which.Should().Contain("'look'").And.Contain("last stage");
    }

    [Test]
    public void Parse_ReadsAReachThatHasToBeClear()
    {
        var file = ContractFixtures.Parse(Json(Objectives.Replace("\"within\": 120", "\"within\": 121, \"seconds\": 120, \"clear\": true")));

        file.Errors.Should().BeEmpty();
        file.Content!.Template("burn-and-run")!.Objectives[4].Spec.Should()
            .Be(ObjectiveSpec.Reach(new ForcePlacement(ForcePlacementKind.NearExtraction)) with { Within = 121, Seconds = 120, Clear = true });
    }

    [Test]
    public void Parse_ReadsAWorkThatSearches()
    {
        var file = ContractFixtures.Parse(Json(Objectives.Replace("\"sites\": 3", "\"sites\": 3, \"find\": true")));

        file.Errors.Should().BeEmpty();
        file.Content!.Template("burn-and-run")!.Objectives[3].Spec.Should().Be(ObjectiveSpec.Work(ForcePlacement.Sectors, 3, 4, "Cut at {map}") with { Find = true });
    }

    [Test]
    public void Parse_ReportsMoreThanSixObjectivesInStages()
    {
        var file = ContractFixtures.Parse(Json(Objectives + """, { "id": "Obj_Ships", "label": "Destroy Ship", "required": false }"""));

        file.Errors.Should().ContainSingle().Which.Should().Contain("burn-and-run").And.Contain("6");
    }

    [TestCase("\"kind\": \"survive\", \"seconds\": 60, \"within\": 30", "within")]
    [TestCase("\"kind\": \"protect\", \"sites\": 1, \"until\": 60, \"within\": 30", "within")]
    [TestCase("\"kind\": \"protect\", \"structures\": \"Obj_Ships\", \"until\": 60", "stage 1")]
    [TestCase("\"kind\": \"reach\", \"place\": \"sectors\", \"sites\": 2", "sites")]
    [TestCase("\"kind\": \"work\", \"sites\": 2", "place")]
    [TestCase("\"kind\": \"work\", \"place\": \"sectors\", \"find\": true", "find")]
    [TestCase("\"kind\": \"reach\", \"place\": \"sectors\", \"find\": true", "find")]
    [TestCase("\"kind\": \"work\", \"place\": \"sectors\", \"radius\": 2", "radius")]
    public void Parse_ReportsParametersThatDontFitTheKind(string parameters, string problem)
    {
        var json = Json(Objectives.Replace("\"id\": \"Obj_Cargo\", \"label\": \"Destroy Cargo\"", $"\"id\": \"extra\", \"label\": \"Extra\", {parameters}"));

        ContractFixtures.Parse(json).Errors.Should().ContainSingle().Which.Should().Contain("'extra'").And.Contain(problem);
    }

    [Test]
    public void Generate_TakesAllObjectivesOfAStagedTemplateInStageOrder()
    {
        var content = ContractFixtures.Parse(Json()).Content!;

        var contracts = new ContractGenerator(content, [content.Template("burn-and-run")!]).Generate(7, 5);

        foreach (var contract in contracts)
        {
            contract.IsStaged.Should().BeTrue();
            contract.Objectives.Select(o => (o.Id, o.Stage)).Should().Equal(
                ("Obj_Radar", 1), ("taps", 1), ("Obj_SAM", 2), ("Obj_Cargo", 2), ("out", 3), ("look", 3));
            contract.Objectives[1].Spec!.Prompt.Should().Be("Cut at Small Town");
            contract.Objectives[4].Notice.Should().Be("Leave Small Town now.");
        }
    }

    [Test]
    public void Briefing_ListsTheRequiredObjectivesByStage()
    {
        BriefingText.Values(Contract(), ContractFixtures.Content())["objective"].Should().Be("Destroy Radar, Cut the line, then Destroy SAM, then Get out");
    }

    [Test]
    public void ObjectiveLines_MergeWithinAStageAndNameIt()
    {
        ContractObjective[] objectives =
        [
            new("a1", "Destroy Target", true, null),
            new("a2", "Destroy Target", true, null),
            new("b1", "Destroy Target", true, null) { Stage = 2 },
            new("b2", "Elimination", false, null) { Stage = 2 }
        ];

        ObjectiveSummary.Lines(objectives).Should().Equal(
            new ObjectiveLine("Destroy Target ×2", true), new ObjectiveLine("Destroy Target", true, 2), new ObjectiveLine("Elimination", false, 2));
    }

    [Test]
    public void StageNotice_IsTheStagesOwnElseItsRequiredObjectives()
    {
        var objectives = Contract().Objectives;

        ContractStages.Notices(objectives, 2).Should().Equal("Destroy SAM");
        ContractStages.Notices(objectives, 3).Should().Equal("Leave Small Town now.");
        ContractStages.Notices(objectives.Select(o => o with { Required = false, Notice = null }).ToList(), 3).Should().Equal("Get out, Look around");
        ContractStages.Notices(objectives, 4).Should().BeEmpty();
    }

    [TestCase("\"objectiveGroup\": 2", true)]
    [TestCase("\"objectiveGroup\": 3", false)]
    [TestCase("\"objectiveCompleted\": \"Obj_Radar\"", true)]
    [TestCase("\"objectiveCompleted\": \"relay\"", false)]
    [TestCase("\"contact\": true", true)]
    [TestCase("\"pickedUp\": \"cargo\"", false)]
    [TestCase("\"pickedUp\": \"any\"", false)]
    [TestCase("\"pickedUp\": \"required\"", true)]
    public void ForceFile_RejectsOnlyTriggersOfLaterStagesUnderAClearedDefence(string when, bool accepted)
    {
        var contracts = ContractFixtures.Parse(ContractFixtures.Json.Replace("\"templates\": [", """
            "templates": [
                {
                  "id": "hold-on", "name": "Hold on", "mission": "CA_TownTurmoil", "region": "Canyons", "map": "Small Town", "type": "defence",
                  "native": "industrial", "employers": ["broker"], "targets": ["haven"],
                  "objectives": [
                    { "id": "Obj_Radar", "label": "Destroy Radar", "required": true },
                    { "id": "depots", "kind": "protect", "sites": 2, "until": "cleared", "label": "Hold", "required": true, "stage": 2 },
                    { "id": "relay", "kind": "reach", "place": "sectors", "label": "Reach", "required": true, "stage": 3 },
                    { "id": "cargo", "kind": "recover", "place": "sectors", "label": "Find", "deliverLabel": "Bring", "required": false, "stage": 3 }
                  ],
                  "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 3000, "forces": ["held"]
                },
            """)).Content!;

        var errors = Held(when, "haven", contracts).Errors.Where(e => e.Contains("hold-on")).ToList();

        if (accepted)
            errors.Should().BeEmpty();
        else
            errors.Should().ContainSingle().Which.Should().Contain("'depots'").And.Contain("never cleared");
    }

    [TestCase("\"objectiveGroup\": 2", true)]
    [TestCase("\"objectiveCompleted\": \"mark\"", true)]
    [TestCase("\"objectiveCompleted\": \"required\"", false)]
    [TestCase("\"afterSeconds\": 5", false)]
    public void ForceFile_ReportsADestroyObjectiveWhoseUnitsComeOnlyAfterIt(string when, bool reported)
    {
        var contracts = ContractFixtures.Parse(ContractFixtures.Json.Replace("\"templates\": [", """
            "templates": [
                {
                  "id": "yard-hit", "name": "Yard hit", "mission": "CA_TownTurmoil", "region": "Canyons", "map": "Small Town", "type": "strike",
                  "native": "industrial", "employers": ["broker"], "targets": ["haven"],
                  "objectives": [
                    { "id": "Obj_Radar", "label": "Destroy Radar", "required": true },
                    { "id": "mark", "kind": "destroy", "tag": "yard", "label": "Clear the yard", "required": true },
                    { "id": "relay", "kind": "reach", "place": "sectors", "label": "Reach", "required": true, "stage": 2 }
                  ],
                  "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 3000, "forces": ["held"]
                },
            """)).Content!;

        var errors = Held(when, "haven", contracts, ", \"tag\": \"yard\"").Errors.Where(e => e.Contains("yard-hit")).ToList();

        if (reported)
            errors.Should().ContainSingle().Which.Should().Contain("'mark'").And.Contain("only after");
        else
            errors.Should().BeEmpty();
    }

    [Test]
    public void ForceFile_ReportsAPickUpOfAnotherKindOfObjective()
    {
        var contracts = ContractFixtures.Parse(ContractFixtures.WithObjectiveKinds.Replace("\"days\": 2, \"basePay\": 2500",
            "\"days\": 2, \"basePay\": 2500, \"forces\": [\"held\"]")).Content!;

        Held("\"pickedUp\": \"relay\"", "industrial", contracts).Errors.Where(e => e.Contains("hold-the-town"))
            .Should().ContainSingle().Which.Should().Contain("'relay'").And.Contain("recover");
    }

    private static ForceFile Held(string when, string faction, ContractContent contracts, string tag = "") => ForceFile.Parse($$"""
        {
          "schemaVersion": 1,
          "squads": [ { "id": "squad", "faction": "{{faction}}", "groups": ["Group"] } ],
          "forces": [ { "id": "held", "start": [ { "squad": "squad" } ], "reinforcements": [ { "squad": "squad", "when": { {{when}} }{{tag}} } ] } ]
        }
        """, contracts);

    private static Contract Contract()
    {
        var content = ContractFixtures.Parse(Json()).Content!;
        return new ContractGenerator(content, [content.Template("burn-and-run")!]).Generate(7, 1).Single();
    }
}
