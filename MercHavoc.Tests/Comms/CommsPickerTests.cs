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

    private static CommsPicker Picker(string lines = Lines, string from = "\"completed\": { }", string to = "\"completed\": { \"always\": true }")
    {
        var picker = new CommsPicker(CommsFixtures.Content(lines, CommsFixtures.Settings.Replace(from, to)), new SeededRandom(1));
        picker.StartMission();
        return picker;
    }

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
        Missions(Picker(to: "\"completed\": { \"chance\": 0 }"), 20, CommsEvent.Completed).Should().AllSatisfy(t => t.Should().BeNull());
        Missions(Picker(to: "\"completed\": { \"chance\": 0.5 }"), 200, CommsEvent.Completed).Count(t => t != null).Should().BeInRange(70, 130);
    }

    [Test]
    public void Raise_PassesOverTheChanceWhenCertain()
    {
        var picker = Picker(to: "\"completed\": { \"chance\": 0 }");
        picker.Raise(CommsEvent.Completed, Situation, 0, certain: true);

        Text(picker.Update(0, false)).Should().Be("Come in.");
    }

    [Test]
    public void Update_HoldsALineBackUntilTheGapSinceTheLastOneIsOver()
    {
        var picker = Picker();
        picker.Raise(CommsEvent.Deployed, Situation, 0);
        picker.Update(0, false).Should().NotBeNull();
        picker.Update(8, true).Should().BeNull();
        picker.Raise(CommsEvent.Quiet, Situation, 30);

        picker.Update(32, false).Should().BeNull("the box was busy until 8");
        Text(picker.Update(33, false)).Should().Be("Nothing.");
    }

    [Test]
    public void Update_SaysAnAlwaysEventsLineInTheGapAheadOfOthers()
    {
        var picker = Picker();
        picker.Raise(CommsEvent.Deployed, Situation, 0);
        picker.Update(0, false);
        picker.Raise(CommsEvent.Quiet, Situation, 5);
        picker.Raise(CommsEvent.Completed, Situation, 6);

        picker.Update(6, true).Should().BeNull("another line is in the box");
        Text(picker.Update(7, false)).Should().Be("Come in.");
    }

    [Test]
    public void Update_WaitsBeforeSpeakingWhenTheEventAsksTo()
    {
        var picker = Picker(to: "\"completed\": { \"wait\": 2 }");
        picker.Raise(CommsEvent.Completed, Situation, 10);

        picker.Update(11.9, false).Should().BeNull();
        Text(picker.Update(12, false)).Should().Be("Come in.");
    }

    [Test]
    public void Update_DropsALineThatWaitedTooLong()
    {
        var picker = Picker();
        picker.Raise(CommsEvent.Deployed, Situation, 0);

        picker.Update(6, true).Should().BeNull();
        picker.Update(6.1, false).Should().BeNull();
    }

    [TestCase("\"always\": true", "Come in.")]
    [TestCase("\"always\": true, \"staleSeconds\": 3", null)]
    public void Update_HoldsAnAlwaysEventsLineForTheBoxUnlessItHasALimit(string rules, string? said)
    {
        var picker = Picker(to: $"\"completed\": {{ {rules} }}");
        picker.Raise(CommsEvent.Completed, Situation, 0);

        picker.Update(9, true).Should().BeNull();
        Text(picker.Update(9.1, false)).Should().Be(said);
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
        var picker = Picker(to: "\"completed\": { \"chance\": 0 }");
        picker.Raise(CommsEvent.Completed, Situation, 1);
        picker.Raise(CommsEvent.Failed, Situation, 2);
        picker.Update(2, false);
        picker.Raise(CommsEvent.Deployed, Situation, 3);
        picker.Update(3, false);
        picker.Raise(CommsEvent.Quiet, Situation, 4);
        picker.Raise(CommsEvent.Deployed, Situation, 5);
        picker.Update(20, false);

        picker.Log.Select(e => (e.Time, e.Event.Name, e.Outcome, e.Line?.Source)).Should().Equal(
            (1, "completed", CommsOutcome.Chance, null), (2, "failed", CommsOutcome.NoLine, null),
            (3, "deployed", CommsOutcome.Said, "fight.md:2"), (20, "quiet", CommsOutcome.Late, null),
            (20, "deployed", CommsOutcome.NoLine, null));
        picker.StartMission();
        picker.Log.Should().BeEmpty();
    }
}
