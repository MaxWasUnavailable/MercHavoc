using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Factions;

namespace MercHavoc.Tests.Contracts;

public class BriefingContentTests
{
    private static readonly ContractContent Content = ContractFixtures.Content();

    private static BriefingContent Briefings(string lines)
    {
        var file = BriefingFile.Parse($$"""{ "schemaVersion": 1, "lines": [ {{lines}} ] }""", Content);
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
    public void Write_IsNullWithoutALineThatFits()
    {
        var contract = ContractFixtures.Contract() with { EmployerName = "", EmployerId = "unknown" };

        Briefings("""{ "text": "{employer} calls." }""").Write(contract, Content).Should().BeNull();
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

    [TestCase("{employer.short} {employer:needs|need} {target.short} gone.", "The Militia needs the raiders gone.")]
    [TestCase("Up. {target.short} {target:is|are} here.", "Up. The raiders are here.")]
    [TestCase("Ask {target.short}{target:'s|'} crews.", "Ask the raiders' crews.")]
    public void Write_FillsTheShortFactionNames(string line, string expected)
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithRaiders, FactionFixtures.HumanFactions(json => json
            .Replace("\"name\": \"Scrap raiders\"", "\"name\": \"Scrap raiders\", \"short\": \"the raiders\"")
            .Replace("\"name\": \"Planetary Militia\"", "\"name\": \"Planetary Militia\", \"short\": \"the Militia\""))).Content!;
        var contract = ContractFixtures.Contract() with { TargetId = "raiders", TargetName = "Scrap raiders" };

        Briefings($$"""{ "text": "{{line}}" }""").Write(contract, content).Should().Be(expected);
    }

    [Test]
    public void Write_TakesTheNameOfAFactionWithoutAShortOne() =>
        Briefings("""{ "text": "{employer.short} vs {target.short}." }""").Write(ContractFixtures.Contract(), Content)
            .Should().Be("Planetary Militia vs HIVE Industrial.");

    [Test]
    public void Write_TakesTheTemplatesLinesBeforeTheGeneralOnes()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithBriefing).Content!;
        var briefings = Briefings("""
            "Hit {target}.", { "when": { "map": "Small Town" }, "text": "Recover it." }
            """);
        var contract = ContractFixtures.Contract() with
        {
            TemplateId = "town-drop", Type = "recovery", Map = "Small Town", Vars = new Dictionary<string, string> { ["goods"] = "fuel drums", ["clerk"] = "Ruis" }
        };

        briefings.Write(contract, content).Should().Be("HIVE Industrial keeps fuel drums at Small Town.");
        briefings.Write(contract with { TargetId = "haven" }, content).Should().Be("Ask for Ruis at Small Town.");
        briefings.Write(contract with { TemplateId = "town-sweep" }, content).Should().Be("Recover it.");
        briefings.Write(contract, content.Without([new TemplateProblem(content.Template("town-drop")!, "broken")]))
            .Should().Be("Recover it.", "a contract of a template that is left out takes the general lines");
    }

    [Test]
    public void Choices_AreTheMostSpecificLinesThatCanBeFilled() =>
        Briefings("""
            "Generic.",
            { "when": { "employer": "militia" }, "text": "A {map}." },
            { "when": { "employer": "militia" }, "text": "B." },
            { "when": { "employer": "militia" }, "text": "{timeLimit} minutes." },
            { "when": { "employer": "broker" }, "text": "Broker." }
            """).Choices(ContractFixtures.Contract(), Content).Should().Equal("A Dune Gateway.", "B.");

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
