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
    public void Parse_RequiresTwoObjectivesWithARequiredOne()
    {
        var json = ContractFixtures.Json.Replace(
            """{ "id": "Obj_Elimination", "label": "Elimination", "required": true },""", "");

        var file = ContractFile.Parse(json);

        file.Content.Should().BeNull();
        file.Errors.Should().Contain(e => e.Contains("town-sweep") && e.Contains("at least 2 objectives"))
            .And.Contain(e => e.Contains("town-sweep") && e.Contains("required objective"));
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
}
