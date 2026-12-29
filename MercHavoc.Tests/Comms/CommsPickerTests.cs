using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Comms;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Comms;

public class CommsPickerTests
{
    private const string Lines = """
        # deployed
        - ops: Read you.
        # quiet
        - ops: Nothing.
        # completed
        - ops: Come in.
        # failed
        ## employer: broker
        - ops: Never here.
        """;

    private static readonly CommsSituation Situation = CommsFixtures.Situation();
    private static readonly CommsSituation Ordered = Situation with { Squadmate = "Pothole" };

    // A line per event.
    private static readonly string AllLines = string.Join("\n", CommsEvent.All.Select(e => $"# {e.Name}\n- ops: {e.Name}"));

    // A picker of the lines, with rules of their own for some events.
    private static CommsPicker Picker(string lines = Lines, params (CommsEvent Event, string Rules)[] rules)
    {
        var settings = rules.Aggregate(CommsFixtures.Settings, (json, r) => CommsFixtures.With(json, r.Event, r.Rules));
        var picker = new CommsPicker(CommsFixtures.Content(lines, settings), new SeededRandom(1));
        picker.StartMission();
        return picker;
    }

    private static CommsPicker Picker(CommsEvent @event, string rules) => Picker(Lines, (@event, rules));

    private static string? Text(CommsSpoken? spoken) => spoken?.Messages[0].Text;

    // What the picker says for the event raised in each of a number of new missions.
    private static List<string?> Missions(CommsPicker picker, int count, CommsEvent? @event = null) => Enumerable.Range(0, count).Select(_ =>
    {
        picker.StartMission();
        picker.Raise(@event ?? CommsEvent.Deployed, Situation, 0);
        return Text(picker.Update(0, false));
    }).ToList();

    [Test]
    public void Update_SaysALineOfTheRaisedEventOnce()
    {
        var picker = Picker();

        picker.Update(0, false).Should().BeNull();
        picker.Raise(CommsEvent.Deployed, Situation, 1);

        Text(picker.Update(1, false)).Should().Be("Read you.");
        picker.Update(2, false).Should().BeNull();
    }

    [Test]
    public void Raise_KeepsToTheEventsChance()
    {
        Missions(Picker(CommsEvent.Completed, "\"chance\": 0, \"staleSeconds\": 9"), 20, CommsEvent.Completed).Should().AllSatisfy(t => t.Should().BeNull());
        Missions(Picker(CommsEvent.Completed, "\"chance\": 0.5, \"staleSeconds\": 9"), 200, CommsEvent.Completed).Count(t => t != null).Should().BeInRange(70, 130);
    }

    [Test]
    public void Raise_PassesOverTheChanceWhenCertain()
    {
        var picker = Picker(CommsEvent.Completed, "\"chance\": 0, \"staleSeconds\": 9");
        picker.Raise(CommsEvent.Completed, Situation, 0, certain: true);

        Text(picker.Update(0, false)).Should().Be("Come in.");
    }

    [Test]
    public void Update_QueuesLinesAndSaysTheMostUrgentThenTheOldestOnceTheBoxIsFree()
    {
        var picker = Picker(AllLines, (CommsEvent.SquadmateLost, "\"urgency\": 1, \"staleSeconds\": 60"),
            (CommsEvent.SiteLost, "\"urgency\": 1, \"staleSeconds\": 60"), (CommsEvent.HullCritical, "\"urgency\": 2, \"staleSeconds\": 60"));
        CommsEvent[] raised = [CommsEvent.SectionLost, CommsEvent.SiteLost, CommsEvent.SquadmateLost, CommsEvent.FirstKill, CommsEvent.HullCritical];
        for (var i = 0; i < raised.Length; i++)
            picker.Raise(raised[i], Situation, i);

        picker.Waiting.Select(w => w.Event).Should().Equal(raised);
        picker.Update(9, true).Should().BeNull("another line is in the box");
        Enumerable.Range(10, 6).Select(i => Text(picker.Update(i, false))).Should().Equal(
            "hull-critical", "site-lost", "squadmate-lost", "section-lost", "first-kill", null);
        picker.Waiting.Should().BeEmpty();
    }

    [Test]
    public void Update_WaitsBeforeSpeakingWhenTheEventAsksTo()
    {
        var picker = Picker(CommsEvent.Completed, "\"wait\": 2, \"staleSeconds\": 9");
        picker.Raise(CommsEvent.Completed, Situation, 10);

        picker.Update(11.9, false).Should().BeNull();
        Text(picker.Update(12, false)).Should().Be("Come in.");
    }

    [TestCase(8, "Come in.")]
    [TestCase(8.1, null)]
    public void Update_DropsALineThatWaitedLongerThanItsEventsLimit(double time, string? said)
    {
        var picker = Picker(CommsEvent.Completed, "\"wait\": 2, \"staleSeconds\": 6");
        picker.Raise(CommsEvent.Completed, Situation, 0);

        picker.Update(time, true).Should().BeNull();
        Text(picker.Update(time, false)).Should().Be(said);
    }

    [Test]
    public void Update_DropsALineOvertakenByANewerOne()
    {
        var picker = Picker(AllLines);
        picker.Raise(CommsEvent.HullLow, Situation, 1);
        picker.Raise(CommsEvent.ObjectiveDone, Situation, 2);
        picker.Raise(CommsEvent.HullCritical, Situation, 2);
        picker.Raise(CommsEvent.Completed, Situation, 2);

        Text(picker.Update(3, false)).Should().Be("hull-critical");
        Text(picker.Update(4, false)).Should().Be("completed");
        picker.Update(5, false).Should().BeNull();
        picker.Log.Take(2).Should().Equal(
            new CommsLogEntry(1, 3, CommsEvent.HullLow, CommsOutcome.Overtaken, null), new CommsLogEntry(2, 3, CommsEvent.ObjectiveDone, CommsOutcome.Overtaken, null));
    }

    [TestCase(1, 2, "", "objective-done", TestName = "Update_SaysALineWhoseOvertakerStillWaits")]
    [TestCase(3, 2, "", "completed", "objective-done", TestName = "Update_SaysALineNewerThanItsOvertaker")]
    [TestCase(1, 0, "\n## employer: broker", "objective-done", TestName = "Update_SaysALineWhoseOvertakerHasNoLine")]
    public void Update_SaysALineThatIsNotOvertaken(double raised, double wait, string condition, params string[] said)
    {
        var picker = Picker(AllLines.Replace("# completed", "# completed" + condition), (CommsEvent.Completed, $"\"wait\": {wait}, \"urgency\": 1, \"staleSeconds\": 60"));
        picker.Raise(CommsEvent.Completed, Situation, 1);
        picker.Raise(CommsEvent.ObjectiveDone, Situation, raised);

        picker.Update(raised, false);
        picker.Update(3, false);
        picker.Update(4, false);

        picker.Log.Where(e => e.Outcome == CommsOutcome.Said).Select(e => e.Event.Name).Take(said.Length).Should().Equal(said);
    }

    [Test]
    public void Update_SaysALineAtMostOnceAMission()
    {
        var picker = Picker();
        picker.Raise(CommsEvent.Deployed, Situation, 0);
        picker.Update(0, false).Should().NotBeNull();
        picker.Raise(CommsEvent.Deployed, Situation, 100);

        picker.Update(100, false).Should().BeNull();
    }

    [Test]
    public void Update_SaysUnsaidLinesFirstAndNeverTheSameTwiceInARow()
    {
        var texts = Missions(Picker("# deployed\n- ops: A.\n- ops: B.\n## employer: militia; difficulty: 3\n- ops: C."), 300);

        texts.Take(3).Should().BeEquivalentTo("A.", "B.", "C.");
        texts.Distinct().Should().HaveCount(3);
        texts.Zip(texts.Skip(1)).Should().OnlyContain(pair => pair.First != pair.Second);
    }

    [Test]
    public void Update_RepeatsTheOnlyLineInALaterMission() =>
        Missions(Picker(), 3).Should().Equal("Read you.", "Read you.", "Read you.");

    [Test]
    public void Update_AnswersOrdersAllMissionAndNeverTheSameTwiceInARow()
    {
        var picker = Picker("# order-hold\n- squad: A.\n- squad: B.\n- squad: C.");
        var texts = Enumerable.Range(0, 100).Select(i =>
        {
            picker.Raise(CommsEvent.OrderHold, Ordered, i * 20);
            return Text(picker.Update(i * 20, false));
        }).ToList();

        texts.Take(3).Should().BeEquivalentTo("A.", "B.", "C.");
        texts.Zip(texts.Skip(1)).Should().OnlyContain(pair => pair.First != null && pair.First != pair.Second);
    }

    [Test]
    public void Raise_LeavesAnOrderShortlyAfterAnAnswerUnanswered()
    {
        var picker = Picker("# order-hold\n- squad: A.\n# order-follow\n- squad: B.");
        picker.Raise(CommsEvent.OrderHold, Ordered, 0);
        picker.Update(1, false).Should().NotBeNull();

        picker.Raise(CommsEvent.OrderFollow, Ordered, 12);
        picker.Update(12, false).Should().BeNull();
        picker.Raise(CommsEvent.OrderFollow, Ordered, 13);
        Text(picker.Update(13, false)).Should().Be("B.");
        picker.Log.Select(e => e.Outcome).Should().Equal(CommsOutcome.Said, CommsOutcome.Soon, CommsOutcome.Said);
    }

    [Test]
    public void Raise_AnswersOnlyTheNewestOrder()
    {
        var picker = Picker("# order-hold\n- squad: A.\n# order-follow\n- squad: B.");
        picker.Raise(CommsEvent.OrderHold, Ordered, 0);
        picker.Raise(CommsEvent.OrderFollow, Ordered, 0);

        Text(picker.Update(0, false)).Should().Be("B.");
        picker.Update(20, false).Should().BeNull();
    }

    [Test]
    public void Update_DrawsSpecificLinesMoreOften()
    {
        var firsts = Enumerable.Range(0, 300).Select(seed =>
        {
            var picker = new CommsPicker(CommsFixtures.Content("# deployed\n- ops: A.\n## employer: militia; difficulty: 3\n- ops: B."), new SeededRandom(seed));
            picker.Raise(CommsEvent.Deployed, Situation, 0);
            return Text(picker.Update(0, false));
        }).ToList();

        firsts.Count(t => t == "B.").Should().BeInRange(195, 255, "it weighs 3 of 4");
    }

    [Test]
    public void Log_TellsWhatWasSaidAndWhyALineWasDropped()
    {
        var picker = Picker(CommsEvent.Completed, "\"chance\": 0, \"staleSeconds\": 9");
        picker.Raise(CommsEvent.Completed, Situation, 1);
        picker.Raise(CommsEvent.Failed, Situation, 2);
        picker.Update(2, false);
        picker.Raise(CommsEvent.Deployed, Situation, 3);
        picker.Update(3, false);
        picker.Raise(CommsEvent.Quiet, Situation, 4);
        picker.Raise(CommsEvent.Deployed, Situation, 5);
        picker.Update(70, false);

        picker.Log.Select(e => (e.Raised, e.Time, e.Event.Name, e.Outcome, e.Line?.Source)).Should().Equal(
            (1, 1, "completed", CommsOutcome.Chance, null), (2, 2, "failed", CommsOutcome.NoLine, null),
            (3, 3, "deployed", CommsOutcome.Said, "fight.md:2"), (4, 70, "quiet", CommsOutcome.Late, null),
            (5, 70, "deployed", CommsOutcome.NoLine, null));
        picker.StartMission();
        picker.Log.Should().BeEmpty();
    }
}
