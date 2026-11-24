using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Forces;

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
    public void Parse_ReadsFormsAgreeingWithFactionNamesAndReportsOthers()
    {
        BriefingFile.Parse(File("""{ "text": "{target} {target:holds|hold} {map}, {employer:its|their} way." }"""), Content).Errors.Should().BeEmpty();

        var file = BriefingFile.Parse(File("""
            { "text": "Hit {target} at {map}." },
            { "text": "{map} {map:is|are} hot." },
            { "text": "{target} {target:holds} it." }
            """), Content);

        file.Content.Should().BeNull();
        file.Errors.Should().HaveCount(2)
            .And.Contain(e => e.Contains("line 2") && e.Contains("{map:is|are}"))
            .And.Contain(e => e.Contains("line 3") && e.Contains("{target:holds}"));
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
    public void Parse_AcceptsConditionsOnWhatLeftOutTemplatesMayHave()
    {
        var partial = Content.Without([new TemplateProblem(Content.Templates[0], "broken")]);

        BriefingFile.Parse(File("""
            { "text": "Hit {target} at {map}." },
            { "when": { "template": "gone", "type": "siege", "region": "Moon", "map": "Crater", "objective": "Destroy Moon" }, "text": "a" }
            """), partial).Errors.Should().BeEmpty();
        BriefingFile.Parse(File("""
            { "text": "Hit {target} at {map}." },
            { "when": { "employer": "guild" }, "text": "a" }
            """), partial).Errors.Should().ContainSingle().Which.Should().Contain("'guild'");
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
    public void Parse_RequiresATaskPartForTheTemplatesLines()
    {
        const string json = """{ "schemaVersion": 1, "parts": [ { "name": "opening", "lines": [ "{employer} is hiring." ] } ] }""";

        BriefingFile.Parse(json, Content).Errors.Should().BeEmpty();
        BriefingFile.Parse(json, ContractFixtures.Parse(ContractFixtures.WithBriefing).Content!).Errors.Should().ContainSingle().Which.Should().Contain("'task'");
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
        contracts.Content.Templates.Where(t => t.Briefing.Count == 0).Select(t => t.Id).Should().BeEmpty("every template has its own lines");

        var generator = new ContractGenerator(contracts.Content!, contracts.Content!.Templates, recipes: ForceRecipeFixtures.Shipped(contracts.Content!).Content!);
        foreach (var contract in Enumerable.Range(0, 3000).SelectMany(seed => generator.Generate(seed, 5)))
        {
            var briefing = file.Content!.Write(contract, contracts.Content);

            briefing.Should().NotBeNull()
                .And.Contain(contract.EmployerName).And.Contain(contract.TargetName).And.Contain(contract.Map)
                .And.NotContainAny("{", "}");
            briefing!.Split(' ').Length.Should().BeLessThanOrEqualTo(MaxWords, briefing);
        }
    }

    [Test]
    public void ShippedFile_NeverFollowsAPluralFactionNameWithASingularVerb()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var file = BriefingFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "briefings.json")), contracts);
        file.Errors.Should().BeEmpty();
        contracts.Factions.Where(f => f.Plural).Select(f => f.Id)
            .Should().BeEquivalentTo(contracts.Factions.Where(f => f.Name.EndsWith("s")).Select(f => f.Id), "the shipped names that read as plurals end in s");

        // One generated contract per template, posted by each of its employers against each target that employer is
        // hostile to, at both ends of its difficulty range.
        var generator = new ContractGenerator(contracts, contracts.Templates, recipes: ForceRecipeFixtures.Shipped(contracts).Content!);
        var samples = Enumerable.Range(0, 200).SelectMany(seed => generator.Generate(seed, 5)).GroupBy(c => c.TemplateId).Select(g => g.First()).ToList();
        samples.Select(c => c.TemplateId).Should().BeEquivalentTo(contracts.Templates.Select(t => t.Id));
        var plural = (from sample in samples
            let template = contracts.Template(sample.TemplateId)!
            from employer in template.Employers.Select(id => contracts.Faction(id)!)
            from target in template.Targets.Where(employer.IsHostileTo).Select(id => contracts.Faction(id)!)
            where employer.Plural || target.Plural
            from difficulty in new[] { template.Difficulty.Min, template.Difficulty.Max }
            select sample with
            {
                EmployerId = employer.Id, EmployerName = employer.Name, TargetId = target.Id, TargetName = target.Name, Difficulty = difficulty
            }).ToList();
        plural.Should().NotBeEmpty();

        // A third-person singular verb ends in s, as does a plural noun, which can't follow a plural name either.
        var problems = (from contract in plural
            from line in file.Content!.Choices(contract, contracts).SelectMany(part => part).Distinct()
            from name in new[] { (contract.EmployerId, contract.EmployerName), (contract.TargetId, contract.TargetName) }
                .Where(f => contracts.Faction(f.Item1)!.Plural).Select(f => f.Item2)
            from match in Regex.Matches(line, Regex.Escape(name) + @" (\w+)").Cast<Match>()
            where match.Groups[1].Value.EndsWith("s")
            select line).Distinct().ToList();
        problems.Should().BeEmpty("no line follows a plural name with a singular verb:\n{0}", string.Join("\n", problems));
    }
}
