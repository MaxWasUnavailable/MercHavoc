using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ContractFileTests
{
    [Test]
    public void Parse_ReadsEmployersFactionsAndTemplates()
    {
        var file = ContractFile.Parse(ContractFixtures.Json);

        file.Errors.Should().BeEmpty();
        var content = file.Content!;
        content.BoardSize.Should().Be(4);
        content.Employers.Should().HaveCount(2);
        content.Faction("haven")!.EnemyType.Should().Be("EnemyTypeData_Haven");
        content.Faction("haven")!.Kind.Should().Be("hive");
        content.Employer("broker")!.Kind.Should().Be("broker");
        var template = content.Templates[0];
        template.Should().BeEquivalentTo(new
        {
            Id = "gateway-raid", Mission = "SD_DuneGateway", Native = "industrial", Days = 3,
            Difficulty = new IntRange(2, 5), TimeLimitMinutes = new IntRange(10, 15), BasePay = 4000
        });
        template.Objectives.Should().HaveCount(4);
        content.Templates[1].TimeLimitMinutes.Should().BeNull();
    }

    [Test]
    public void Parse_ReportsBrokenReferences()
    {
        var json = ContractFixtures.Json
            .Replace("\"employers\": [\"militia\"]", "\"employers\": [\"guild\"]")
            .Replace("\"targets\": [\"haven\"]", "\"targets\": [\"pirates\"]");

        var file = ContractFile.Parse(json);

        file.Content.Should().BeNull();
        file.Errors.Should().Contain(e => e.Contains("town-sweep") && e.Contains("guild"))
            .And.Contain(e => e.Contains("broker") && e.Contains("pirates"));
    }

    [Test]
    public void Parse_RequiresARequiredObjective()
    {
        var json = ContractFixtures.Json.Replace(
            """{ "id": "Obj_Elimination", "label": "Elimination", "required": true },""", "");

        var file = ContractFile.Parse(json);

        file.Content.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("town-sweep").And.Contain("required objective");
    }

    [Test]
    public void Parse_ReadsObjectiveKinds()
    {
        var file = ContractFile.Parse(ContractFixtures.WithObjectiveKinds);

        file.Errors.Should().BeEmpty();
        file.Content!.Template("hold-the-town")!.Objectives.Should().BeEquivalentTo(new[]
        {
            new ObjectiveOption("Obj_Elimination", "Elimination", false),
            new ObjectiveOption("hold", "Hold out", true, ObjectiveSpec.Survive(180)),
            new ObjectiveOption("relay", "Reach the relay", false, ObjectiveSpec.Reach(new ForcePlacement(ForcePlacementKind.Sector, "North"), 40))
        }, o => o.WithStrictOrdering());
    }

    [Test]
    public void Parse_ReportsObjectiveKindsWithBadParameters()
    {
        var json = ContractFixtures.WithObjectiveKinds
            .Replace("\"seconds\": 180", "\"seconds\": 0")
            .Replace("\"place\": \"sector:North\"", "\"place\": \"nearPlayer\"")
            .Replace("""{ "id": "Obj_Elimination", "label": "Elimination", "required": false }""",
                """{ "id": "Obj_Elimination", "label": "Elimination", "required": false, "radius": 5 }""")
            .Replace("""{ "id": "Obj_Cargo", "label": "Destroy Cargo", "required": false }""",
                """{ "id": "Obj_Cargo", "kind": "escort", "label": "Escort", "required": false }""");

        var file = ContractFile.Parse(json);

        file.Content.Should().BeNull();
        file.Errors.Should().HaveCount(4)
            .And.Contain(e => e.Contains("'hold'") && e.Contains("seconds"))
            .And.Contain(e => e.Contains("'relay'") && e.Contains("nearPlayer"))
            .And.Contain(e => e.Contains("'Obj_Elimination'") && e.Contains("radius"))
            .And.Contain(e => e.Contains("'Obj_Cargo'") && e.Contains("escort"));
    }

    [Test]
    public void Parse_ReportsAKindWithoutLabelAndAPlaceAtASurviveObjective()
    {
        var json = ContractFixtures.WithObjectiveKinds
            .Replace("\"label\": \"Hold out\"", "\"label\": \"\"")
            .Replace("\"place\": \"sector:North\"", "\"place\": \"nearObjective:hold\"");

        var file = ContractFile.Parse(json);

        file.Errors.Should().HaveCount(2)
            .And.Contain(e => e.Contains("'hold'") && e.Contains("label"))
            .And.Contain(e => e.Contains("'relay'") && e.Contains("survive"));
    }

    [Test]
    public void Parse_KeepsContractsWithinTheMostObjectives()
    {
        var json = ContractFixtures.WithObjectiveKinds
            .Replace("""{ "id": "Obj_Elimination", "label": "Elimination", "required": false }""",
                """{ "id": "Obj_Elimination", "label": "Elimination", "required": true }""")
            .Replace("\"label\": \"Hold out\", \"required\": true", "\"label\": \"Hold out\", \"required\": false")
            .Replace("\"radius\": 40 }", "\"radius\": 40 }, { \"id\": \"scout\", \"kind\": \"reach\", \"label\": \"Scout\", \"place\": \"waveArea\" }");

        var file = ContractFile.Parse(json);

        file.Errors.Should().ContainSingle().Which.Should().Contain("hold-the-town").And.Contain($"exceed {ContractFile.MaxObjectives}");
    }

    [Test]
    public void Parse_RequiresAnEnemyTypeForTargetsOtherThanTheNativeFaction()
    {
        var json = ContractFixtures.Json.Replace(", \"enemyType\": \"EnemyTypeData_Haven\"", "");

        var file = ContractFile.Parse(json);

        file.Errors.Should().Contain(e => e.Contains("gateway-raid") && e.Contains("haven") && e.Contains("enemyType"));
    }

    [Test]
    public void Parse_RejectsUnknownFields()
    {
        var file = ContractFile.Parse(ContractFixtures.Json.Replace("\"boardSize\"", "\"boardSiz\""));

        file.Content.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("boardSiz");
    }

    [Test]
    public void Parse_ReadsDestroyObjectivesAndTheSquadCap()
    {
        var file = ContractFile.Parse(ContractFixtures.WithDestroy.Replace("foreman\", \"required\": true }", "foreman\", \"required\": true, \"tag\": \"target-squad\" }"));

        file.Errors.Should().BeEmpty();
        var template = file.Content!.Template("foreman-hit")!;
        template.Objectives[1].Should().Be(new ObjectiveOption("mark", "Assassinate the foreman", true, ObjectiveSpec.Destroy("target-squad")));
        template.MaxSquadmates.Should().Be(1);
        file.Content.Template("gateway-raid")!.MaxSquadmates.Should().BeNull();
    }

    [Test]
    public void Parse_ReportsBadDestroyObjectivesAndSquadCaps()
    {
        var json = ContractFixtures.WithDestroy
            .Replace("foreman\", \"required\": true }", "foreman\", \"required\": true, \"seconds\": 5, \"tag\": \"\" }")
            .Replace("\"maxSquadmates\": 1", "\"maxSquadmates\": 4")
            .Replace("\"forces\": [\"haven-garrison\"]", "\"forces\": []");

        var file = ContractFile.Parse(json);

        file.Errors.Should().HaveCount(4)
            .And.Contain(e => e.Contains("'mark'") && e.Contains("seconds"))
            .And.Contain(e => e.Contains("'mark'") && e.Contains("tag"))
            .And.Contain(e => e.Contains("'foreman-hit'") && e.Contains("maxSquadmates"))
            .And.Contain(e => e.Contains("'foreman-hit'") && e.Contains("forces"));
    }
}