using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class BriefingFileTests
{
    private static readonly ContractContent Content = ContractFixtures.Content();

    // Longer briefings run past the contract details panel.
    private const int MaxWords = 65;

    private static string File(string lines) => $$"""
        {
          "schemaVersion": 1,
          "parts": [
            { "name": "opening", "lines": [ { "text": "{employer} is hiring." } ] },
            { "name": "task", "lines": [ {{lines}} ] }
          ]
        }
        """;

    [Test]
    public void Parse_ReadsPartsLinesAndConditions()
    {
        var file = BriefingFile.Parse(File("""
            { "text": "Hit {target} at {map}." },
            { "when": { "employer": "militia", "map": ["Dune Gateway", "Small Town"], "difficulty": { "min": 3 } }, "text": "Militia work." }
            """), Content);

        file.Errors.Should().BeEmpty();
        var parts = file.Content!.Parts;
        parts.Select(p => p.Name).Should().Equal("opening", "task");
        var line = parts[1].Lines[1];
        line.When.Values.Should().BeEquivalentTo(new System.Collections.Generic.Dictionary<string, string[]>
        {
            ["employer"] = ["militia"], ["map"] = ["Dune Gateway", "Small Town"]
        });
        line.When.Difficulty.Should().Be(new IntRange(3, 10));
        line.When.Count.Should().Be(3);
    }

    [Test]
    public void Parse_ReportsUnknownPlaceholdersAndStrayBraces()
    {
        var file = BriefingFile.Parse(File("""
            { "text": "Hit {target} at {map}." },
            { "text": "Kill {boss}." },
            { "text": "Open { brace." },
            { "text": "Close } brace." }
            """), Content);

        file.Content.Should().BeNull();
        file.Errors.Should().HaveCount(3)
            .And.Contain(e => e.Contains("task") && e.Contains("{boss}"))
            .And.Contain(e => e.Contains("line 3") && e.Contains("brace"))
            .And.Contain(e => e.Contains("line 4") && e.Contains("brace"));
    }

    [Test]
    public void Parse_ReportsConditionsThatMatchNothing()
    {
        var file = BriefingFile.Parse(File("""
            { "text": "Hit {target} at {map}." },
            { "when": { "employer": "guild" }, "text": "a" },
            { "when": { "map": "Moon" }, "text": "b" },
            { "when": { "employerKind": "pirate" }, "text": "c" },
            { "when": { "objective": "Destroy Moon" }, "text": "d" },
            { "when": { "weather": "rain" }, "text": "e" },
            { "when": { "difficulty": { "min": 6, "max": 4 } }, "text": "f" },
            { "when": { "difficulty": { "max": 11 } }, "text": "g" },
            { "when": { "type": "siege" }, "text": "h" }
            """), Content);

        file.Content.Should().BeNull();
        file.Errors.Should().HaveCount(8)
            .And.Contain(e => e.Contains("line 9") && e.Contains("'siege'"))
            .And.Contain(e => e.Contains("line 8") && e.Contains("difficulty"))
            .And.Contain(e => e.Contains("'guild'"))
            .And.Contain(e => e.Contains("'Moon'"))
            .And.Contain(e => e.Contains("'pirate'"))
            .And.Contain(e => e.Contains("'Destroy Moon'"))
            .And.Contain(e => e.Contains("'weather'"))
            .And.Contain(e => e.Contains("difficulty"));
    }

    [Test]
    public void Parse_MatchesDuelBriefingsToDuelContracts()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithDuels).Content!;
        var json = File("""
            { "text": "Hit {target} at {map}." },
            { "when": { "type": "duel" }, "text": "Settle it with {target}'s squad." }
            """);

        BriefingFile.Parse(json, Content).Errors.Should().ContainSingle().Which.Should().Contain("'duel'");
        var file = BriefingFile.Parse(json, content);

        file.Errors.Should().BeEmpty();
        file.Content!.Parts[1].Lines[1].When.Values["type"].Should().Equal("duel");
    }

    [Test]
    public void Parse_RequiresAFallbackLineInEveryPart()
    {
        var file = BriefingFile.Parse(File("""
            { "when": { "employer": "militia" }, "text": "Militia work at {map}." },
            { "text": "{timeLimit} minutes." }
            """), Content);

        file.Content.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("task").And.Contain("fallback");
    }

    [Test]
    public void Parse_RejectsUnknownFields()
    {
        var file = BriefingFile.Parse(File("""{ "text": "Hit {target} at {map}.", "colour": "red" }"""), Content);

        file.Content.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("colour");
    }

    [Test]
    public void Parse_RejectsOtherSchemaVersionsAndBrokenJson()
    {
        BriefingFile.Parse("""{ "schemaVersion": 2, "parts": [] }""", Content).Errors.Should().ContainSingle(e => e.Contains("schemaVersion"));
        BriefingFile.Parse("{ nope", Content).Errors.Should().ContainSingle();
        BriefingFile.Parse("""{ "schemaVersion": 1, "parts": [] }""", Content).Errors.Should().ContainSingle(e => e.Contains("no parts"));
    }

    [Test]
    public void ShippedFile_GivesEveryGeneratedContractAShortBriefingNamingItsEmployerTargetAndMap()
    {
        var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content");
        var contracts = ContractFixtures.Shipped();
        contracts.Errors.Should().BeEmpty();
        var file = BriefingFile.Parse(System.IO.File.ReadAllText(Path.Combine(folder, "briefings.json")), contracts.Content!);
        file.Errors.Should().BeEmpty();
        file.Content!.Parts.SelectMany(p => p.Lines).SelectMany(l => l.When.Values.TryGetValue("type", out var types) ? types : []).Distinct()
            .Should().BeEquivalentTo(contracts.Content!.Templates.Select(t => t.Type).Distinct(), "every mission type has its own lines");

        var generator = new ContractGenerator(contracts.Content!, contracts.Content!.Templates);
        foreach (var contract in Enumerable.Range(0, 3000).SelectMany(seed => generator.Generate(seed, 5)))
        {
            var briefing = file.Content!.Write(contract, contracts.Content);

            briefing.Should().NotBeNull()
                .And.Contain(contract.EmployerName).And.Contain(contract.TargetName).And.Contain(contract.Map)
                .And.NotContainAny("{", "}");
            briefing!.Split(' ').Length.Should().BeLessThanOrEqualTo(MaxWords, briefing);
        }
    }
}
