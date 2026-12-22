using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Forces;

namespace MercHavoc.Tests.Contracts;

public class ContractPointTests
{
    private const string Points =
        "\"points\": [ { \"name\": \"north-yard\", \"x\": 371, \"y\": 125 }, { \"name\": \"south-yard\", \"x\": 374, \"y\": 53 }, { \"name\": \"gate\", \"x\": 352, \"y\": 87 } ],";

    private static readonly string Json = ContractFixtures.Json.Replace("\"templates\": [", $$"""
        "templates": [
            {
              "id": "strongbox", "name": "Strongbox", "mission": "OS_Checkpoint", "region": "Canyons", "map": "Checkpoint", "type": "recovery",
              "native": "industrial", "employers": ["broker"], "targets": ["haven"], {{Points}}
              "objectives": [
                { "id": "box", "kind": "recover", "label": "Find", "deliverLabel": "Bring", "place": "points", "required": true },
                { "id": "scan", "kind": "reach", "label": "Scan", "place": "point:gate", "required": false }
              ],
              "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 2500, "recipe": "garrison"
            },
        """);

    [Test]
    public void Generate_DrawsTheOrderOfThePointsByContract()
    {
        var file = ContractFixtures.Parse(Json);

        file.Errors.Should().BeEmpty();
        var template = file.Content!.Template("strongbox")!;
        var generator = new ContractGenerator(file.Content!, [template]);
        var contracts = generator.Generate(7, 60);
        contracts.Should().AllSatisfy(c => c.Points.Should().BeEquivalentTo(template.Points));
        contracts.Select(c => c.Points[0].Name).Distinct().Should().BeEquivalentTo("north-yard", "south-yard", "gate");
        generator.Generate(7, 60).Select(c => c.Points[0]).Should().Equal(contracts.Select(c => c.Points[0]));
        contracts[0].Objectives.Select(o => o.Spec!.Place).Should()
            .Equal(new ForcePlacement(ForcePlacementKind.Points), new ForcePlacement(ForcePlacementKind.Point, "gate"));
    }

    [Test]
    public void Point_IsTheFirstDrawnOrTheNamedOne()
    {
        ContractPoint[] drawn = [new("south", new ContractSite(374, 53)), new("north", new ContractSite(371, 125))];

        ContractPoint.At(drawn, new ForcePlacement(ForcePlacementKind.Points)).Should().Be(drawn[0]);
        ContractPoint.At(drawn, new ForcePlacement(ForcePlacementKind.Point, "north")).Should().Be(drawn[1]);
        ContractPoint.At(drawn, new ForcePlacement(ForcePlacementKind.Point, "west")).Should().BeNull();
        ContractPoint.At([], new ForcePlacement(ForcePlacementKind.Points)).Should().BeNull();
    }

    [TestCase(Points, "", "'box'", "names the points")]
    [TestCase(Points, "", "'scan'", "names the point 'gate'")]
    [TestCase("point:gate", "point:dam", "'scan'", "names the point 'dam'")]
    [TestCase("point:gate", "point:", "'scan'", "needs a place")]
    [TestCase("\"place\": \"points\"", "\"place\": \"sectors\"", "point 'north-yard'", "is used by nothing")]
    [TestCase("\"name\": \"south-yard\"", "\"name\": \"north-yard\"", "point 'north-yard'", "used twice")]
    [TestCase("\"name\": \"south-yard\"", "\"name\": \"South yard\"", "point 'South yard'", "small letters")]
    [TestCase("\"name\": \"south-yard\", ", "", "point ''", "small letters")]
    [TestCase("\"x\": 374, ", "", "point 'south-yard'", "an x and a y above 0")]
    [TestCase(Points, "\"points\": [],", "points", "1 to 8")]
    [TestCase("{ \"name\": \"south-yard\", \"x\": 374, \"y\": 53 }", "null", "points", "1 to 8")]
    public void Parse_ReportsPointsThatDontFit(string from, string to, string entry, string problem)
    {
        Json.Should().Contain(from);

        ForceRecipeFixtures.Parse(ForceRecipeFixtures.Json, Json.Replace(from, to)).Errors
            .Concat(ContractFixtures.Parse(Json.Replace(from, to)).Errors)
            .Should().Contain(e => e.Contains("strongbox") && e.Contains(entry) && e.Contains(problem));
    }

    [Test]
    public void ForceRecipeFile_SpawnsAtThePointsOfTemplatesThatHaveThem()
    {
        var recipes = ForceRecipeFixtures.Json.Replace("\"recipes\": [", """
            "recipes": [
                { "id": "visit", "label": "Visit", "missionTypes": [], "weight": 1, "payMultiplier": 1, "start": [ { "pattern": "patrol", "share": 1, "at": "points", "order": "guard" } ] },
            """);
        var contracts = Json.Replace("\"recipe\": \"garrison\"", "\"recipe\": \"visit\"").Replace("\"place\": \"points\"", "\"place\": \"sectors\"");

        ForceRecipeFixtures.Parse(recipes, contracts).Errors.Should().BeEmpty();
        ForceRecipeFixtures.Parse(recipes, contracts.Replace(Points, "").Replace("point:gate", "sectors"))
            .Errors.Should().ContainSingle().Which.Should().Contain("'strongbox'").And.Contain("'visit'").And.Contain("the points");
    }

    [Test]
    public void ForceRecipeFile_SpawnsNoRecipeAtANamedPoint()
    {
        var recipes = ForceRecipeFixtures.Json.Replace("\"recipes\": [", """
            "recipes": [
                { "id": "visit", "label": "Visit", "missionTypes": [], "weight": 1, "payMultiplier": 1, "start": [ { "pattern": "patrol", "share": 1, "at": "point:gate", "order": "guard" } ] },
            """);

        ForceRecipeFixtures.Parse(recipes, Json).Errors.Should().Contain(e => e.Contains("can't spawn at a named point"));
    }

    [TestCase("points")]
    [TestCase("point:gate")]
    public void ForceRecipeFile_SendsNoHostilityToPoints(string at)
    {
        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHostility.Replace("\"order\": \"assault\"", $"\"at\": \"{at}\", \"order\": \"assault\""))
            .Errors.Should().Contain(e => e.Contains("hostility 1") && e.Contains(at.Split(':')[0]));
    }

    [Test]
    public void ForceFile_SpawnsAtThePointsOfATemplateThatHasThem()
    {
        var placed = ForceFixtures.Json.Replace("\"at\": \"nearObjective:Obj_Radar\"", "\"at\": \"point:gate\"");
        var withPoints = ContractFixtures.Json.Replace("\"id\": \"gateway-raid\",", $"\"id\": \"gateway-raid\", {Points}");

        ForceFixtures.Parse(placed, withPoints).Errors.Should().BeEmpty();
        ForceFixtures.Parse(placed).Errors.Should().ContainSingle().Which.Should().Contain("'gateway-raid'").And.Contain("the point 'gate'");
    }
}
