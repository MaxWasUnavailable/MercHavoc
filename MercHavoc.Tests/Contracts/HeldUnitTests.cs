using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class HeldUnitTests
{
    private const string Escort = """{ "id": "Obj_Escort", "label": "Bring the Tortoise in", "required": true, "escortTo": "site" }""";
    private const string Protect = "\"kind\": \"protect\", \"unit\": \"Obj_Escort\", \"until\": 210";
    private const string Guns = "\"guns\": [ { \"x\": 267, \"y\": 330 }, { \"x\": 339, \"y\": 316 } ]";
    private const string Hold = $$"""{ "id": "hold", "label": "Hold the yard", {{Protect}}, {{Guns}}, "required": true, "stage": 2 }""";

    private static readonly string Json = ContractFixtures.Json.Replace("\"templates\": [", $$"""
        "templates": [
            {
              "id": "west-yard", "name": "West yard", "mission": "FP_Crossing-Escort", "region": "Fortress Pass", "map": "Crossing", "type": "escort",
              "native": "industrial", "employers": ["broker"], "targets": ["haven"], "site": { "x": 313, "y": 287 },
              "objectives": [ {{Escort}}, {{Hold}} ],
              "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 2500, "recipe": "garrison"
            },
        """);

    [Test]
    public void Generate_HoldsTheEscortedUnitWithItsGuns()
    {
        var file = ContractFixtures.Parse(Json);

        file.Errors.Should().BeEmpty();
        var contract = new ContractGenerator(file.Content!, [file.Content!.Template("west-yard")!]).Generate(7, 1).Single();
        var hold = contract.Objectives.Single(o => o.Id == "hold").Spec!;
        hold.Place.Should().BeNull();
        hold.Protect.Should().BeEquivalentTo(new ProtectTerms(0, Seconds: 210)
        {
            Unit = "Obj_Escort",
            Guns = [new ContractSite(267, 330), new ContractSite(339, 316)]
        });
    }

    [TestCase(Protect, Protect + ", \"sites\": 1", "sites, structures or a unit")]
    [TestCase("\"unit\": \"Obj_Escort\", ", "", "sites, structures or a unit")]
    [TestCase(Protect, Protect + ", \"place\": \"site\"", "place")]
    [TestCase(Protect, Protect + ", \"health\": 100", "health")]
    [TestCase(Protect, Protect + ", \"lose\": 1", "lose")]
    [TestCase("\"unit\": \"Obj_Escort\"", "\"unit\": \"Obj_Other\"", "'Obj_Other'")]
    [TestCase("\"stage\": 2", "\"stage\": 1", "earlier stage")]
    [TestCase(Guns, "\"guns\": []", "guns")]
    [TestCase("{ \"x\": 267, \"y\": 330 }", "{ \"x\": 267 }", "guns")]
    [TestCase("{ \"x\": 267, \"y\": 330 }", "{ \"y\": 330 }", "guns")]
    [TestCase("{ \"x\": 267, \"y\": 330 }", "null", "guns")]
    [TestCase("{ \"x\": 267, \"y\": 330 }", "{ \"x\": 1, \"y\": 1 }, { \"x\": 2, \"y\": 1 }, { \"x\": 3, \"y\": 1 }, { \"x\": 4, \"y\": 1 }, { \"x\": 5, \"y\": 1 }, { \"x\": 6, \"y\": 1 }",
        "1 to 6")]
    [TestCase("{ \"x\": 267, \"y\": 330 }", "{ \"x\": 299, \"y\": 273 }", "20 from the site")]
    [TestCase(Protect, "\"kind\": \"survive\", \"seconds\": 9", "guns need kind protect")]
    [TestCase(Protect + ", " + Guns, "\"kind\": \"survive\", \"seconds\": 9, \"unit\": \"Obj_Escort\"", "unit need kind protect")]
    public void Parse_ReportsAHoldThatDoesntFit(string from, string to, string problem)
    {
        Json.Should().Contain(from);

        ContractFixtures.Parse(Json.Replace(from, to)).Errors.Should().ContainSingle().Which.Should().Contain("west-yard").And.Contain("'hold'").And.Contain(problem);
    }

    [TestCase("\"required\": true, \"escortTo\": \"site\"", "\"required\": false, \"escortTo\": \"site\"")]
    [TestCase(", \"escortTo\": \"site\"", "")]
    public void Parse_ReportsAUnitThatNeedntHaveArrived(string from, string to)
    {
        ContractFixtures.Parse(Json.Replace(from, to)).Errors.Should().Contain(e => e.Contains("'hold'") && e.Contains("'Obj_Escort'") && e.Contains("escortTo"));
    }

    [TestCase("{ \"x\": 333, \"y\": 287 }")]
    [TestCase("{ \"x\": 313, \"y\": 307 }")]
    public void Parse_LetsGunsStandTwentyFromTheSite(string gun)
    {
        ContractFixtures.Parse(Json.Replace("{ \"x\": 267, \"y\": 330 }", gun)).Errors.Should().BeEmpty();
    }

    [Test]
    public void Parse_LetsGunsStandAnywhereWithoutAnEscort()
    {
        var json = Json.Replace(", \"escortTo\": \"site\"", "").Replace("\"unit\": \"Obj_Escort\"", "\"sites\": 1").Replace("{ \"x\": 267, \"y\": 330 }", "{ \"x\": 313, \"y\": 268 }");

        ContractFixtures.Parse(json).Errors.Should().BeEmpty();
    }
}
