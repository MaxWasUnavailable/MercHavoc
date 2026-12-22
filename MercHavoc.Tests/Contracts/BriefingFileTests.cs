using System.Collections.Generic;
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

    // A briefing is one to three sentences.
    private const int MaxWords = 45;

    private static string File(string lines) => $$"""{ "schemaVersion": 1, "lines": [ {{lines}} ] }""";

    [Test]
    public void Parse_ReadsLinesAndConditions()
    {
        var file = BriefingFile.Parse(File("""
            { "text": "Hit {target} at {map}." },
            { "when": { "employer": "militia", "map": ["Dune Gateway", "Small Town"], "difficulty": { "min": 3 } }, "text": "Militia work." }
            """), Content);

        file.Errors.Should().BeEmpty();
        var line = file.Content!.Lines.Should().HaveCount(2).And.Subject.Last();
        line.When.Values.Should().BeEquivalentTo(new Dictionary<string, string[]>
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
            .And.Contain(e => e.Contains("line 2") && e.Contains("{boss}"))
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
        file.Content!.Lines[1].When.Values["type"].Should().Equal("duel");
    }

    [Test]
    public void Parse_RequiresAFallbackLine()
    {
        var file = BriefingFile.Parse(File("""
            { "when": { "employer": "militia" }, "text": "Militia work at {map}." },
            { "text": "{timeLimit} minutes." }
            """), Content);

        file.Content.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("fallback");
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
        BriefingFile.Parse("""{ "schemaVersion": 2, "lines": [] }""", Content).Errors.Should().ContainSingle(e => e.Contains("schemaVersion"));
        BriefingFile.Parse("{ nope", Content).Errors.Should().ContainSingle();
        BriefingFile.Parse("""{ "schemaVersion": 1, "lines": [] }""", Content).Errors.Should().ContainSingle(e => e.Contains("fallback"));
    }

    private static BriefingContent Shipped(ContractContent contracts)
    {
        var file = BriefingFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "briefings.json")), contracts);
        file.Errors.Should().BeEmpty();
        return file.Content!;
    }

    [Test]
    public void Shipped_GivesEveryGeneratedContractABriefing()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var briefings = Shipped(contracts);
        var generator = new ContractGenerator(contracts, contracts.Templates, recipes: ForceRecipeFixtures.Shipped(contracts).Content!);

        foreach (var contract in Enumerable.Range(0, 3000).SelectMany(seed => generator.Generate(seed, 5)))
            briefings.Write(contract, contracts).Should().NotBeNull().And.NotContainAny("{", "}");
    }

    [Test]
    public void Shipped_GivesEveryTemplateAlternativeShortLinesForEachOfItsContracts()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var briefings = Shipped(contracts);

        foreach (var contract in Situations(contracts))
        {
            var situation = $"{contract.TemplateId}, {contract.EmployerId} against {contract.TargetId}, difficulty {contract.Difficulty}";
            contracts.Template(contract.TemplateId)!.Briefing.Should().NotBeEmpty(situation);
            var lines = briefings.Choices(contract, contracts);
            lines.Distinct().Should().HaveCountGreaterThan(1, situation);
            foreach (var line in lines)
            {
                line.Should().Contain(contract.Map, situation);
                line.Split(' ').Length.Should().BeLessThanOrEqualTo(MaxWords, line);
                line.Should().MatchRegex(@"^[A-Z][ -~]*[.!?]$").And.NotContain("  ");
            }
        }
    }

    [Test]
    public void Shipped_ShowsEveryLineOfATemplateButItsFallbackToSomeContract()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var briefings = Shipped(contracts);

        foreach (var situations in Situations(contracts).GroupBy(c => c.TemplateId))
        {
            var lines = contracts.Template(situations.Key)!.Briefing;
            var shown = situations.SelectMany(c => briefings.Choices(c, contracts).Select(text => (Contract: c, Text: text))).ToList();
            lines.Where(l => !l.IsFallback && !shown.Any(s => l.When.Matches(BriefingCondition.Facts(s.Contract, contracts), s.Contract.Difficulty) &&
                    s.Text == BriefingText.Fill(l.Text, BriefingText.Values(s.Contract, contracts), BriefingText.Plural(s.Contract, contracts))))
                .Select(l => l.Text).Should().BeEmpty(situations.Key);
        }
    }

    [Test]
    public void Shipped_NeverFollowsAPluralFactionNameWithASingularVerb()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var briefings = Shipped(contracts);
        contracts.Factions.Where(f => f.Plural).Select(f => f.Id)
            .Should().BeEquivalentTo(contracts.Factions.Where(f => f.Name.EndsWith("s")).Select(f => f.Id), "the shipped names that read as plurals end in s");

        // A third-person singular verb ends in s, as does a plural noun, which can't follow a plural name either.
        var problems = (from contract in Situations(contracts)
            from line in briefings.Choices(contract, contracts)
            from faction in new[] { contracts.Faction(contract.EmployerId)!, contracts.Faction(contract.TargetId)! }
            where faction.Plural && Regex.IsMatch(line, $@"({Regex.Escape(faction.Name)}|{Regex.Escape(faction.Short ?? faction.Name)}) \w*s\b", RegexOptions.IgnoreCase)
            select line).Distinct().ToList();
        problems.Should().BeEmpty("no line follows a plural name with a singular verb:\n{0}", string.Join("\n", problems));
    }

    // Contracts of every template: a few generated ones, whose objectives and vars differ, posted by each of its employers
    // against each target that employer is hostile to, at both ends of its difficulty range.
    private static List<Contract> Situations(ContractContent contracts)
    {
        var generator = new ContractGenerator(contracts, contracts.Templates, recipes: ForceRecipeFixtures.Shipped(contracts).Content!);
        var samples = Enumerable.Range(0, 400).SelectMany(seed => generator.Generate(seed, 5)).GroupBy(c => c.TemplateId).SelectMany(g => g.Take(8)).ToList();
        samples.Select(c => c.TemplateId).Distinct().Should().BeEquivalentTo(contracts.Templates.Select(t => t.Id));
        return (from sample in samples
            let template = contracts.Template(sample.TemplateId)!
            from employer in template.Employers.Select(id => contracts.Faction(id)!)
            from target in template.Targets.Where(employer.IsHostileTo).Select(id => contracts.Faction(id)!)
            from difficulty in new[] { template.Difficulty.Min, template.Difficulty.Max }
            select sample with
            {
                EmployerId = employer.Id, EmployerName = employer.Name, TargetId = target.Id, TargetName = target.Name, Difficulty = difficulty
            }).ToList();
    }
}
