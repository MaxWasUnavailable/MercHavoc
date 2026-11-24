using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Factions;

namespace MercHavoc.Tests.Contracts;

public class BriefingContentTests
{
    private static readonly ContractContent Content = ContractFixtures.Content();

    private static BriefingContent Briefings(params string[] parts)
    {
        var json = $$"""{ "schemaVersion": 1, "parts": [ {{string.Join(",", parts.Select(p => $$"""{ "lines": [ {{p}} ] }"""))}} ] }""";
        var file = BriefingFile.Parse(json, Content);
        file.Errors.Should().BeEmpty();
        return file.Content!;
    }

    [Test]
    public void Write_FillsThePlaceholdersFromTheContract()
    {
        var briefings = Briefings("""
            { "text": "" },
            { "when": { "employer": "militia" }, "text": "{employer} vs {target} at {map}, {region}: {objective}. {contract}, difficulty {difficulty}, {days} days, {pay}, {bonus} per bonus, {salvage} salvage, {timeLimit} min." }
            """);

        var contract = ContractFixtures.Contract(900);
        contract = contract with { Objectives = [..contract.Objectives, new ContractObjective("Obj_Turrets", "Destroy Turret", true, null)] };

        briefings.Write(contract, Content).Should().Be(
            "Planetary Militia vs HIVE Industrial at Dune Gateway, Open Dunes: Destroy Radar, Destroy Turret. Gateway raid, difficulty 3, 3 days, " +
            "7,000 Scrip, 500 Scrip per bonus, 20% salvage, 15 min.");
    }

    [Test]
    public void Write_TakesTheMostSpecificMatchingLines()
    {
        var briefings = Briefings("""
            { "text": "Generic." },
            { "when": { "employer": "militia" }, "text": "Militia." },
            { "when": { "employerKind": "military", "difficulty": { "min": 3 } }, "text": "Hard military." },
            { "when": { "employer": "broker", "difficulty": { "min": 3 }, "map": "Dune Gateway" }, "text": "Broker." }
            """);
        var contract = ContractFixtures.Contract();

        briefings.Write(contract, Content).Should().Be("Hard military.");
        briefings.Write(contract with { Difficulty = 2 }, Content).Should().Be("Militia.");
        briefings.Write(contract with { EmployerId = "unknown", Difficulty = 2 }, Content).Should().Be("Generic.");
    }

    [Test]
    public void Write_MatchesTheMainObjectivesAndTargetKinds()
    {
        var briefings = Briefings("""
            { "text": "Generic." },
            { "when": { "objective": "Elimination" }, "text": "Elimination." },
            { "when": { "objective": "Destroy Radar", "targetKind": "hive" }, "text": "Radar." }
            """);

        briefings.Write(ContractFixtures.Contract(), Content).Should().Be("Radar.");
        briefings.Write(ContractFixtures.Contract() with { TargetId = "unknown" }, Content).Should().Be("Generic.");
    }

    [Test]
    public void Write_MatchesTheMissionType()
    {
        var briefings = Briefings("""
            { "text": "Generic." },
            { "when": { "type": "strike" }, "text": "Strike." },
            { "when": { "type": "strike", "difficulty": { "min": 3 } }, "text": "Hard strike." }
            """);
        var contract = ContractFixtures.Contract() with { Type = "strike" };

        briefings.Write(contract, Content).Should().Be("Hard strike.");
        briefings.Write(contract with { Difficulty = 2 }, Content).Should().Be("Strike.");
        briefings.Write(contract with { Type = "convoy" }, Content).Should().Be("Generic.");
        briefings.Write(contract with { Type = null }, Content).Should().Be("Generic.");
    }

    [Test]
    public void Write_PicksAmongEqualLinesByTheContractId()
    {
        var briefings = Briefings("""{ "text": "A." }, { "text": "B." }, { "text": "C." }""");
        var contract = ContractFixtures.Contract();

        var ids = Enumerable.Range(0, 100).Select(n => $"c-{n}").ToList();

        var texts = ids.Select(id => briefings.Write(contract with { Id = id }, Content)).ToList();

        texts.Distinct().Should().HaveCount(3);
        ids.Select(id => briefings.Write(contract with { Id = id, Difficulty = 4 }, Content)).Should().Equal(texts);
    }

    [Test]
    public void Write_LeavesOutLinesWhoseDataIsMissing()
    {
        var briefings = Briefings("""
            { "text": "No rush." },
            { "when": { "employer": "militia" }, "text": "{timeLimit} minutes." },
            { "when": { "employer": "militia" }, "text": "{employer} waits." }
            """);
        var contract = ContractFixtures.Contract();

        briefings.Write(contract, Content).Should().Be("Planetary Militia waits.");
        briefings.Write(contract with { EmployerName = "" }, Content).Should().Be("No rush.");
        briefings.Write(contract with { EmployerName = "", TimeLimitSeconds = 600 }, Content).Should().Be("10 minutes.");
    }

    [Test]
    public void Write_JoinsOneLinePerPartAndSkipsEmptyLines()
    {
        var briefings = Briefings(
            """{ "text": "{employer} calls." }""",
            """{ "text": "" }""",
            """{ "text": "Hit {target}." }""");

        briefings.Write(ContractFixtures.Contract(), Content).Should().Be("Planetary Militia calls. Hit HIVE Industrial.");
        briefings.Write(ContractFixtures.Contract() with { EmployerName = "", TargetName = "" }, Content).Should().BeNull();
    }

    [Test]
    public void Write_AgreesWithTheNumberOfTheFactionNames()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithRaiders, FactionFixtures.HumanFactions()).Content!;
        var briefings = Briefings("""{ "text": "{target} {target:holds|hold} {map}; {employer} {employer:pays|pay}." }""");
        var contract = ContractFixtures.Contract();

        briefings.Write(contract, content).Should().Be("HIVE Industrial holds Dune Gateway; Planetary Militia pays.");
        briefings.Write(contract with { TargetId = "raiders", TargetName = "Scrap raiders" }, content)
            .Should().Be("Scrap raiders hold Dune Gateway; Planetary Militia pays.");
    }

    [Test]
    public void Write_TakesTheTaskFromTheTemplatesLines()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithBriefing).Content!;
        var file = BriefingFile.Parse("""
            { "schemaVersion": 1, "parts": [
              { "name": "opening", "lines": [ "Job." ] },
              { "name": "task", "lines": [ "Hit {target}.", { "when": { "type": "recovery", "map": "Small Town" }, "text": "Recover it." } ] } ] }
            """, content);
        file.Errors.Should().BeEmpty();
        var contract = ContractFixtures.Contract() with
        {
            TemplateId = "town-drop", Type = "recovery", Map = "Small Town", Vars = new Dictionary<string, string> { ["goods"] = "fuel drums", ["clerk"] = "Ruis" }
        };

        file.Content!.Write(contract, content).Should().Be("Job. HIVE Industrial keeps fuel drums at Small Town.");
        file.Content.Write(contract with { TargetId = "haven" }, content).Should().Be("Job. Ask for Ruis at Small Town.");
        file.Content.Write(contract with { TemplateId = "town-sweep" }, content).Should().Be("Job. Recover it.");
        file.Content.Write(contract, content.Without([new TemplateProblem(content.Template("town-drop")!, "broken")]))
            .Should().Be("Job. Recover it.", "a contract of a template that is left out takes the general lines");
    }

    [Test]
    public void Choices_AreTheFilledLinesEachPartCanPick()
    {
        var briefings = Briefings(
            """{ "text": "Generic." }, { "when": { "employer": "militia" }, "text": "A {map}." }, { "when": { "employer": "militia" }, "text": "B." }""",
            """{ "text": "" }, { "when": { "employer": "militia" }, "text": "{timeLimit} minutes." }""",
            """{ "when": { "employer": "broker" }, "text": "Broker." }, { "text": "Late." }""");

        briefings.Choices(ContractFixtures.Contract(), Content).Should().BeEquivalentTo(new[]
        {
            new[] { "A Dune Gateway.", "B." }, [""], ["Late."]
        }, o => o.WithStrictOrdering());
    }

    [Test]
    public void Fill_NeverLeavesBraces()
    {
        var values = new Dictionary<string, string?> { ["map"] = "Mill", ["timeLimit"] = null };

        BriefingText.Fill("At {map}.", values).Should().Be("At Mill.");
        BriefingText.Fill("{timeLimit} min.", values).Should().BeNull();
        BriefingText.Fill("{boss} at {map}.", values).Should().BeNull();
        BriefingText.Fill("At {map", values).Should().BeNull();
    }
}
