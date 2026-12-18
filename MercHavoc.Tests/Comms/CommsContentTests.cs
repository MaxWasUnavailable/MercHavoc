using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Comms;

namespace MercHavoc.Tests.Comms;

public class CommsContentTests
{
    private static readonly CommsSituation Situation = CommsFixtures.Situation();

    private static IEnumerable<string> Texts(string text, CommsSituation situation, CommsEvent? @event = null) =>
        CommsFixtures.Content(text).Candidates(@event ?? CommsEvent.Deployed, situation).Select(c => c.Messages[0].Text);

    [Test]
    public void Candidates_AreTheEventsLinesWhoseConditionsAllMatch()
    {
        const string text = """
            # deployed
            - ops: Generic.
            ## employer: militia | broker; difficulty: 2-3
            - ops: Both.
            ## employer: broker
            - ops: Other employer.
            ## employer: militia; difficulty: 4+
            - ops: Harder.
            ## targetKind: raiders
            - ops: Kind.
            # quiet
            - ops: Other event.
            """;

        Texts(text, Situation).Should().Equal("Generic.", "Both.", "Kind.");
        CommsFixtures.Content(text).Candidates(CommsEvent.Deployed, Situation).Select(c => c.Line.Weight).Should().Equal(1, 3, 2);
    }

    [TestCase("standing: Hunted | Hostile", true)]
    [TestCase("standing: Neutral", false)]
    [TestCase("targetStanding: Neutral", false)]
    [TestCase("hull: -70", true)]
    [TestCase("hull: 70+", false)]
    [TestCase("squad: 0", true)]
    [TestCase("time: 1+", false)]
    [TestCase("bonus: yes", true)]
    [TestCase("bonus: no", false)]
    public void Candidates_MatchWhatTheMissionIsLike(string condition, bool matches)
    {
        var situation = Situation with { Standing = "Hunted", Hull = 62, Squad = 0, Bonus = true };

        Texts($"# objective-done\n## {condition}\n- ops: Yes.", situation, CommsEvent.ObjectiveDone).Any().Should().Be(matches);
    }

    [Test]
    public void Candidates_MatchWhatIsInbound()
    {
        const string text = "# inbound\n## inbound: boss\n- ops: Boss.\n## inbound: patrol\n- ops: Patrol.";

        Texts(text, Situation with { Inbound = "boss" }, CommsEvent.Inbound).Should().Equal("Boss.");
    }

    [Test]
    public void Candidates_FillTheirPlaceholders()
    {
        Texts("""
            # deployed
            - ops: {unit} of {outfit} at {map}, {region}.
            - ops: {contract}, {difficulty}, {pay}, {bonus}, {salvage}.
            - ops: {target} {target:has|have} it in for {employer}.
            """, Situation).Should().Equal(
            "Creaker of Dust Dogs at Dune Gateway, Open Dunes.",
            "Gateway raid, 3, 7,000 Scrip, 500 Scrip, 20%.",
            "Scrap raiders have it in for Planetary Militia.");
        Texts("# squadmate-lost\n- ops: {squadmate}, Base.", Situation with { Squadmate = "Badger" }, CommsEvent.SquadmateLost).Should().Equal("Badger, Base.");
        Texts("# escorted-lost\n- ops: {escorted}, Base.", Situation with { Escorted = "Mule #2" }, CommsEvent.EscortedLost).Should().Equal("Mule #2, Base.");
        Texts("# section-lost\n- ops: That {section}.\n- bay: {section} gone.", Situation with { Section = "left arm" }, CommsEvent.SectionLost)
            .Should().Equal("That left arm.", "Left arm gone.");
        Texts("# first-kill\n- ops: One {kill}.", Situation with { Kill = "Lifter" }, CommsEvent.FirstKill).Should().Equal("One Lifter.");
        Texts("# objective-failed\n- ops: {objective}, then.", Situation with { Objective = "Destroy SAM" }, CommsEvent.ObjectiveFailed).Should().Equal("Destroy SAM, then.");
    }

    [TestCase("I know {target.short}.", "I know the raiders.")]
    [TestCase("{target.short} {target:is|are} here.", "The raiders are here.")]
    [TestCase("Up. {target.short}? {target.short}.", "Up. The raiders? The raiders.")]
    [TestCase("Well... {target.short}, then {target.short}.", "Well... the raiders, then the raiders.")]
    [TestCase("{employer.short} called.", "Planetary Militia called.")]
    public void Candidates_SayFactionsByTheirShortNames(string text, string said) =>
        Texts($"# deployed\n- ops: {text}", Situation).Should().Equal(said);

    [Test]
    public void Candidates_LeaveOutALineAPlaceholderHasNoValueFor()
    {
        const string text = "# deployed\n- ops: {timeLimit} minutes.\n- ops: {unit}, Base.\n  bay: Within {timeLimit} minutes.\n- ops: Read you.";

        Texts(text, Situation).Should().Equal("Read you.");
        Texts(text, CommsFixtures.Situation(CommsFixtures.Contract with { TimeLimitSeconds = 600 })).Should().Equal("10 minutes.", "Creaker, Base.", "Read you.");
    }

    [Test]
    public void Candidates_CarryTheirSpeakersWithTheEmployersContactAsTheClient()
    {
        var content = CommsFixtures.Content("# deployed\n- client: Hello.\n  ops: Yes.");

        content.Candidates(CommsEvent.Deployed, Situation).Single().Messages.Should().Equal(
            new SpokenMessage("<Militia> Sgt.", "#243A1C", "Hello."), new SpokenMessage("<Base> Ops", "#102030", "Yes."));
        content.Candidates(CommsEvent.Deployed, CommsFixtures.Situation(CommsFixtures.Contract with { EmployerId = "broker", EmployerName = "HIVE broker" }))
            .Single().Messages[0].Should().Be(new SpokenMessage("HIVE broker", "#2A2A2A", "Hello."));
    }
}
