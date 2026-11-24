using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Forces;

namespace MercHavoc.Tests.Contracts;

public class ContractSiteTests
{
    private const string Site = "\"site\": { \"x\": 313, \"y\": 287 },";

    private static readonly string Json = ContractFixtures.Json.Replace("\"templates\": [", $$"""
        "templates": [
            {
              "id": "west-yard", "name": "West yard", "mission": "FP_Crossing-Escort", "region": "Fortress Pass", "map": "Crossing", "type": "escort",
              "native": "industrial", "employers": ["broker"], "targets": ["haven"], {{Site}}
              "objectives": [
                { "id": "Obj_Escort", "label": "Bring the Tortoise in", "required": true, "escortTo": "site" },
                { "id": "Obj_Turret", "label": "Destroy Turret", "required": false },
                { "id": "yard", "kind": "protect", "label": "Hold the yard", "sites": 1, "place": "site", "until": 60, "required": true, "stage": 2 }
              ],
              "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 2500, "recipe": "garrison"
            },
        """);

    [Test]
    public void Generate_GivesTheContractItsSiteAndTheEscortToIt()
    {
        var file = ContractFixtures.Parse(Json);

        file.Errors.Should().BeEmpty();
        var contract = new ContractGenerator(file.Content!, [file.Content!.Template("west-yard")!]).Generate(7, 1).Single();
        contract.Site.Should().Be(new ContractSite(313, 287));
        contract.Objectives.Where(o => o.ToSite).Select(o => o.Id).Should().Equal("Obj_Escort");
        contract.Objectives.Single(o => o.Id == "yard").Spec!.Place.Should().Be(new ForcePlacement(ForcePlacementKind.Site));
        contract.Type.Should().Be("escort");
        ObjectiveSummary.Lines(contract.Objectives).Select(l => (l.Text, l.Stage)).Should()
            .Equal(("Bring the Tortoise in", 1), ("Destroy Turret", 1), ("Hold the yard", 2));
    }

    [TestCase(Site, "", "'Obj_Escort'", "site")]
    [TestCase(Site, "\"site\": { \"x\": 313 },", "site needs", "y")]
    [TestCase("\"escortTo\": \"site\"", "\"escortTo\": \"sectors\"", "'Obj_Escort'", "must be site")]
    [TestCase("\"required\": true, \"escortTo\": \"site\" }", "\"required\": true }, { \"id\": \"Obj_Late\", \"label\": \"Late\", \"required\": false, \"stage\": 2, \"escortTo\": \"site\" }",
        "'Obj_Late'", "stage 1")]
    [TestCase("\"kind\": \"protect\"", "\"kind\": \"protect\", \"escortTo\": \"site\"", "'yard'", "no kind")]
    public void Parse_ReportsASiteThatDoesntFit(string from, string to, string entry, string problem)
    {
        Json.Should().Contain(from);

        ContractFixtures.Parse(Json.Replace(from, to)).Errors.Should().Contain(e => e.Contains("west-yard") && e.Contains(entry) && e.Contains(problem));
    }

    [Test]
    public void Parse_ReportsAKindedObjectiveAtAMissingSite()
    {
        ContractFixtures.Parse(Json.Replace(Site, "")).Errors.Should().Contain(e => e.Contains("'yard'") && e.Contains("site"));
    }

    [Test]
    public void Parse_ReportsADeliveryToAMissingSite()
    {
        var json = Json.Replace(Site, "").Replace(", \"escortTo\": \"site\"", "").Replace(
            "\"kind\": \"protect\", \"label\": \"Hold the yard\", \"sites\": 1, \"place\": \"site\", \"until\": 60",
            "\"kind\": \"recover\", \"label\": \"Find\", \"deliverLabel\": \"Bring\", \"place\": \"sectors\", \"deliverTo\": \"site\"");

        ContractFixtures.Parse(json).Errors.Should().ContainSingle().Which.Should().Contain("'yard'").And.Contain("names the site");
    }

    [Test]
    public void Parse_ReportsASecondEscortToTheSite()
    {
        ContractFixtures.Parse(Json.Replace("\"label\": \"Destroy Turret\", \"required\": false", "\"label\": \"Destroy Turret\", \"required\": false, \"escortTo\": \"site\""))
            .Errors.Should().ContainSingle().Which.Should().Contain("west-yard").And.Contain("more than one escortTo");
    }

    [Test]
    public void ForceFile_SpawnsAtTheSiteOfATemplateThatHasOne()
    {
        var placed = ForceFixtures.Json.Replace("\"at\": \"nearObjective:Obj_Radar\"", "\"at\": \"site\"");
        var withSite = ContractFixtures.Json.Replace("\"id\": \"gateway-raid\",", $"\"id\": \"gateway-raid\", {Site}");

        ForceFixtures.Parse(placed, withSite).Errors.Should().BeEmpty();
        ForceFixtures.Parse(placed).Errors.Should().ContainSingle().Which.Should().Contain("'gateway-raid'").And.Contain("the site");
    }

    [TestCase("\"start\": [ { \"pattern\": \"patrol\", \"share\": 1, \"at\": \"site\" } ]")]
    [TestCase("\"start\": [ { \"pattern\": \"patrol\", \"share\": 1 } ], \"reinforcements\": [ { \"pattern\": \"patrol\", \"share\": 1, \"at\": \"site\", \"when\": { \"afterSeconds\": 5 } } ]")]
    public void ForceRecipeFile_SpawnsAtTheSiteOfTemplatesThatHaveOne(string spawns)
    {
        var recipes = ForceRecipeFixtures.Json.Replace("\"recipes\": [", $$"""
            "recipes": [
                { "id": "relay", "label": "Relay", "missionTypes": [], "weight": 1, "payMultiplier": 1, {{spawns}} },
            """);
        var contracts = Json.Replace("\"recipe\": \"garrison\"", "\"recipe\": \"relay\"");

        ForceRecipeFixtures.Parse(recipes, contracts).Errors.Should().BeEmpty();
        ForceRecipeFixtures.Parse(recipes, contracts.Replace(Site, "")
                .Replace(", \"escortTo\": \"site\"", "").Replace("\"place\": \"site\"", "\"place\": \"sectors\""))
            .Errors.Should().ContainSingle().Which.Should().Contain("'west-yard'").And.Contain("'relay'").And.Contain("the site");
    }

    [Test]
    public void ForceRecipeFile_SendsNoHostilityToTheSite()
    {
        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHostility.Replace("\"order\": \"assault\"", "\"at\": \"site\", \"order\": \"assault\""))
            .Errors.Should().ContainSingle().Which.Should().Contain("hostility 1").And.Contain("the site");
    }

    [Test]
    public void On_TurnsWithTheMap()
    {
        var map = new MapExtent(new Vector2(100, 50), new Vector2(800, 650));
        var site = new ContractSite(313, 287);

        site.On(map, false).Should().Be(new Vector2(313, 287));
        site.On(map, true).Should().Be(new Vector2(587, 413));
    }

    private static readonly Vector2[] Path = [new(209, 301), new(309, 301), new(672, 271)];

    [TestCase(405, 255, 2, TestName = "Route_LeavesThePathAtTheStretchNearestTheSite")]
    [TestCase(209, 301, 0, TestName = "Route_EndsAtASiteOnAWaypoint")]
    [TestCase(90, 310, 0, TestName = "Route_LeavesOutPointsBeyondTheSite")]
    public void Route(float x, float y, int kept)
    {
        EscortRoute.To(new Vector2(67, 301), Path, new Vector2(x, y)).Should().Equal([.. Path.Take(kept), new Vector2(x, y)]);
    }

    // A path that bends back below the line of its first stretch, with the site beside its second, and the same backwards.
    [Test]
    public void Route_MeasuresToTheStretchNotItsLine()
    {
        var start = new Vector2(31, 136);
        Vector2[] bent = [new(278, 156), new(677, 209)];
        EscortRoute.To(start, bent, new Vector2(535, 160)).Should().Equal(new Vector2(278, 156), new Vector2(535, 160));

        Vector2[] mirrored = [new(278, 156), new(31, 136)];
        EscortRoute.To(new Vector2(677, 209), mirrored, new Vector2(535, 160)).Should().Equal(new Vector2(535, 160));
    }

    [Test]
    public void Route_FromItsFirstWaypointGoesOnAlongThePath()
    {
        EscortRoute.To(Path[0], Path, new Vector2(405, 255)).Should().Equal(Path[0], Path[1], new Vector2(405, 255));
    }

    [Test]
    public void Route_WithoutAPathGoesStraightToTheSite()
    {
        EscortRoute.To(new Vector2(67, 301), [], new Vector2(405, 255)).Should().Equal(new Vector2(405, 255));
    }
}
