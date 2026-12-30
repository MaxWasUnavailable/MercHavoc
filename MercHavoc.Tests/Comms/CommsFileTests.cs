using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Comms;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Reputations;

namespace MercHavoc.Tests.Comms;

public class CommsFileTests
{
    [Test]
    public void Parse_ReadsEventsConditionsAndExchanges()
    {
        var file = CommsFixtures.Parse([("a.md", """
            A note, then a rule.
            ---
            # deployed
            Another note.
            - ops: {unit}, Base.

            - bay: Who had the 14 spanner.
              ops: Not me.

            ## employer: militia | broker; difficulty: 6+ | 2; hull: -70
            - client: Only for those.

            ## any
            - ops: Back to no conditions.

            # inbound
            - ops: More.
            """), ("_format.md", "- nobody: Not read.")]);

        file.Errors.Should().BeEmpty();
        var lines = file.Content!.Lines;
        lines.Select(l => (l.Event.Name, l.Source, l.Weight)).Should().Equal(
            ("deployed", "a.md:5", 1), ("deployed", "a.md:7", 1), ("deployed", "a.md:11", 4), ("deployed", "a.md:14", 1), ("inbound", "a.md:17", 1));
        lines[1].Messages.Should().Equal(new CommsMessage("bay", "Who had the 14 spanner."), new CommsMessage("ops", "Not me."));
        lines[2].When.Words.Values["employer"].Should().Equal("militia", "broker");
        lines[2].When.Numbers["difficulty"].Should().Equal(new CommsRange(6, null), new CommsRange(2, 2));
        lines[2].When.Numbers["hull"].Should().Equal(new CommsRange(null, 70));
    }

    [TestCase("- ops: Out of nowhere.", 1, "a line before the first event")]
    [TestCase("## employer: militia", 1, "conditions before the first event")]
    [TestCase("# first-blood", 1, "unknown event 'first-blood'")]
    [TestCase("### deployed", 1, "a heading is '# event' or '## conditions'")]
    [TestCase("#deployed", 1, "a heading is '# event' or '## conditions'")]
    [TestCase("# deployed\n## weather: rain", 2, "unknown condition 'weather'")]
    [TestCase("# deployed\n## employer", 2, "a condition is 'key: value'")]
    [TestCase("# deployed\n## employer: pirates", 2, "condition 'employer': no contract has 'pirates'")]
    [TestCase("# deployed\n## standing: Adored", 2, "condition 'standing': no contract has 'Adored'")]
    [TestCase("# deployed\n## employer: militia; employer: broker", 2, "condition 'employer' is given twice")]
    [TestCase("# deployed\n## difficulty: hard", 2, "condition 'difficulty' takes 5, 6+, -4 or 1-4")]
    [TestCase("# deployed\n## difficulty: 6-2", 2, "condition 'difficulty' takes 5, 6+, -4 or 1-4")]
    [TestCase("# deployed\n## bonus: yes", 2, "condition 'bonus' doesn't go with deployed")]
    [TestCase("# inbound\n## inbound: circus", 2, "condition 'inbound': no contract has 'circus'")]
    [TestCase("# deployed\n- Who's there?", 2, "a line is '- speaker: text', an answer under it is indented without the '-'")]
    [TestCase("# deployed\n-ops: Hello.", 2, "a line is '- speaker: text', an answer under it is indented without the '-'")]
    [TestCase("# deployed\n+ops: Hello.", 2, "a line is '- speaker: text', an answer under it is indented without the '-'")]
    [TestCase("# deployed\n* ops: Hello.", 2, "a line is '- speaker: text', an answer under it is indented without the '-'")]
    [TestCase("# deployed\n- ops: Hello.\n  - bay: Hello yourself.", 3, "a line is '- speaker: text', an answer under it is indented without the '-'")]
    [TestCase("# deployed\n- ops: Hello.\n  and the rest of it", 3, "a line is '- speaker: text', an answer under it is indented without the '-'")]
    [TestCase("# deployed\n  ops: Hello.", 2, "an answer without a line above it")]
    [TestCase("# deployed\n- ops: Hello.\nA note.\n  bay: Yes.", 4, "an answer without a line above it")]
    [TestCase("# deployed\n- boss: Hello.", 2, "unknown speaker 'boss'")]
    [TestCase("# deployed\n- big_boss: Hello.", 2, "unknown speaker 'big_boss'")]
    [TestCase("# deployed\n- squad: Hello.", 2, "speaker 'squad' doesn't go with deployed")]
    [TestCase("# deployed\n- ops:", 2, "the text is missing")]
    [TestCase("# deployed\n- ops: Hello {unit.", 2, "a brace isn't matched; braces only enclose placeholders")]
    [TestCase("# deployed\n- ops: Hello {targt}.", 2, "unknown placeholder {targt} under deployed")]
    [TestCase("# deployed\n- ops: Lost {squadmate}.", 2, "unknown placeholder {squadmate} under deployed")]
    [TestCase("# deployed\n- ops: In {days} days.", 2, "unknown placeholder {days} under deployed")]
    [TestCase("# deployed\n- ops: They {map:is|are}.", 2, "{map:is|are} isn't a form: write {employer:singular|plural} or {target:singular|plural}")]
    [TestCase("# deployed\n- ops: Café.", 2, "plain ASCII without '<' only")]
    [TestCase("# deployed\n- ops: <b>Hello.", 2, "plain ASCII without '<' only")]
    [TestCase("# failed\n- ops: This line is one letter longer than what would fit.", 2, "51 characters with the longest values, at most 50")]
    public void Parse_SkipsABadLineAndLoadsTheRest(string text, int row, string problem)
    {
        var file = CommsFixtures.Parse([("fight.md", text), ("good.md", "# deployed\n- ops: Read you.")]);

        file.Errors.Should().Equal($"comms/fight.md:{row}: {problem}");
        file.Content!.Lines.Select(l => l.Messages[0].Text).Should().Contain("Read you.");
    }

    [TestCase("# deployed\n## employer: pirates\n- ops: Skipped.\n## any\n- ops: Kept.")]
    [TestCase("# quiet\n#deployed\n## employer: militia\n- ops: Skipped.\n# deployed\n- ops: Kept.")]
    [TestCase("# quiet\n### deployed\n- ops: Skipped.\n## any\n- ops: Also skipped.\n# deployed\n- ops: Kept.")]
    [TestCase("# no-event\n- ops: Skipped.\n# deployed\n- ops: Kept.")]
    [TestCase("# deployed\n- ops: Skipped {x}.\n  bay: Also skipped.\n- ops: Kept.")]
    [TestCase("# deployed\n- ops: Skipped.\n  bay: With its {x}.\n- ops: Kept.")]
    public void Parse_SkipsWhatABadRowCovers(string text)
    {
        var file = CommsFixtures.Parse(text);

        file.Errors.Should().ContainSingle();
        file.Content!.Lines.Should().ContainSingle().Which.Messages.Should().Equal(new CommsMessage("ops", "Kept."));
    }

    [Test]
    public void Parse_NamesBothPlacesOfADuplicateText()
    {
        var file = CommsFixtures.Parse([("a.md", "# deployed\n- ops: Read you."), ("b.md", "# quiet\n- bay: Read you.\n- ops: Nothing.")]);

        file.Errors.Should().Equal("comms/b.md:2: same text as comms/a.md:2");
        file.Content!.Lines.Select(l => l.Source).Should().Equal("a.md:2", "b.md:3");
    }

    [Test]
    public void Parse_AllowsTheTextOfALineLeftOut()
    {
        var file = CommsFixtures.Parse("# deployed\n- ops: Read you.\n  bay: {x}\n- bay: Read you.");

        file.Errors.Should().Equal("comms/fight.md:3: unknown placeholder {x} under deployed");
        file.Content!.Lines.Select(l => l.Source).Should().Equal("fight.md:4");
    }

    [Test]
    public void Parse_MeasuresALineWithItsLongestValues()
    {
        var text = "# deployed\n- ops: {outfit} " + new string('a', 69);

        CommsFixtures.Parse(text).Errors.Should().BeEmpty();
        CommsFixtures.Parse(text + "a").Errors.Should().Equal("comms/fight.md:2: 111 characters with the longest values, at most 110");
    }

    [TestCase("{unit}")]
    [TestCase("{squadmate}")]
    public void Vocabulary_MeasuresAUnitPlaceholderAsALongestNickname(string placeholder) =>
        new CommsVocabulary(CommsFixtures.Contracts, ReputationFixtures.Rules.Standing, null, null, ["Rust"]).MaxLength(placeholder)
            .Should().Be(UnitNickname.MaxLength);

    [TestCase("\"schemaVersion\": 1", "\"schemaVersion\": 2", "schemaVersion")]
    [TestCase("\"#102030\"", "\"blue\"", "speaker 'ops': the color must be #RRGGBB")]
    [TestCase("\"<Base> Bay\"", "\"\"", "speaker 'bay': the name is missing")]
    [TestCase("\"{employer}\"", "\"{boss}\"", "speaker 'client': unknown placeholder {boss}")]
    [TestCase("\"bay\":", "\"the_bay\":", "speaker 'the_bay': the id must be")]
    [TestCase("\"client\":", "\"customer\":", "there is no speaker 'client'")]
    [TestCase("\"contacts\": { \"militia\"", "\"contacts\": { \"pirates\"", "contact 'pirates': no such employer")]
    [TestCase("\"deployed\": { \"staleSeconds\": 60 }", "\"deployed\": { \"chance\": 2 }", "event 'deployed': chance must be from 0 to 1")]
    [TestCase("\"deployed\": { \"staleSeconds\": 60 }", "\"deployed\": { \"wait\": -2 }", "event 'deployed': wait can't be negative")]
    [TestCase("\"deployed\": { \"staleSeconds\": 60 }", "\"deployed\": { \"staleSeconds\": -2 }", "event 'deployed': staleSeconds is required and can't be negative")]
    [TestCase("\"deployed\": { \"staleSeconds\": 60 }", "\"deployed\": { \"wait\": 1 }", "event 'deployed': staleSeconds is required and can't be negative")]
    [TestCase("\"deployed\": { \"staleSeconds\": 60 }", "\"deployed\": { \"below\": 5 }", "event 'deployed': it takes no below")]
    [TestCase(", \"below\": 50", "", "event 'hull-low': below must be above 0")]
    [TestCase("\"deployed\": { \"staleSeconds\": 60 }", "\"landed\": { }", "unknown event 'landed'")]
    [TestCase("\"deployed\": { \"staleSeconds\": 60 },", "", "event 'deployed' is missing")]
    [TestCase("\"speakers\"", "\"speaker\"", "Invalid")]
    public void Parse_ReportsProblemsInTheSettings(string from, string to, string problem)
    {
        var file = CommsFixtures.Parse("# deployed\n- ops: Read you.", CommsFixtures.Settings.Replace(from, to));

        file.Content.Should().BeNull();
        file.Errors.Should().Contain(e => e.StartsWith("comms/comms.json: ") && e.Contains(problem));
    }

    [Test]
    public void Parse_ReadsTheSettings()
    {
        var settings = CommsFixtures.Content("", "\uFEFF" + CommsFixtures.Settings
            .Replace("\"completed\": { \"staleSeconds\": 60 }", "\"completed\": { \"chance\": 0.9, \"wait\": 2, \"urgency\": 1, \"staleSeconds\": 3 }")).Settings;

        settings.Speakers["ops"].Should().Be(new CommsSpeaker("<Base> Ops", "#102030"));
        settings.Contacts["militia"].Name.Should().Be("<Militia> Sgt.");
        settings.Rules(CommsEvent.Completed).Should().Be(new CommsEventRules(0.9, 2, 1, 3, null));
        settings.Rules(CommsEvent.Quiet).Should().Be(new CommsEventRules(1, 0, 0, 60, 75));
    }

    [Test]
    public void ShippedFiles_HaveNoProblems()
    {
        var file = CommsFixtures.Shipped();

        file.Errors.Should().BeEmpty();
        file.Content!.Lines.Should().NotBeEmpty();
    }

    [Test]
    public void ShippedFiles_GiveEveryContractAChoiceOfLines()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var content = CommsFixtures.Shipped(contracts).Content!;

        foreach (var template in contracts.Templates)
            foreach (var employer in template.Employers)
            {
                var contract = CommsFixtures.Contract with { TemplateId = template.Id, Type = template.Type, EmployerId = employer };
                var situation = new CommsSituation(contract, contracts) { Unit = "Creaker", Outfit = "Dust Dogs" };
                var because = $"of {template.Id} for {employer}";

                var openers = content.Candidates(CommsEvent.Deployed, situation);
                openers.Count(l => l.Line.When.ToString().Contains("type:")).Should().BeGreaterThanOrEqualTo(2, because);
                openers.Count(l => l.Line.Messages[0].Speaker == CommsSettings.Client).Should().BeGreaterThanOrEqualTo(2, because);
                content.Candidates(CommsEvent.Completed, situation).Count(l => l.Line.Messages[0].Speaker == CommsSettings.Client).Should().BePositive(because);
                foreach (var @event in new[] { CommsEvent.Completed, CommsEvent.Failed, CommsEvent.TimeShort, CommsEvent.SiteLost, CommsEvent.ObjectiveDone })
                    content.Candidates(@event, situation).Should().HaveCountGreaterThanOrEqualTo(2, because);
            }
    }
}
