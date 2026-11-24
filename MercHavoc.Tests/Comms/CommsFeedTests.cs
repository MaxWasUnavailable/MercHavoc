using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Comms;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Contracts;

namespace MercHavoc.Tests.Comms;

public class CommsFeedTests
{
    private static readonly ContractObjective Main = new("clear", "Clear the town", true, null);

    private static readonly ContractObjective Bonus = new("crates", "Crates", false, null);

    // A line per event, with the placeholder the event has of its own.
    private static readonly string Lines = string.Join("\n", CommsEvent.All.Select(e =>
        $"# {e.Name}\n- ops: {e.Name}{string.Concat(e.Placeholders.Select(p => $" {{{p}}}"))}{(e == CommsEvent.ObjectiveDone ? " {bonus}" : "")}"));

    private CommsPicker _picker = null!;
    private CommsFeed _feed = null!;
    private MissionSnapshot _mission = null!;
    private CommsMoment _now = null!;

    [SetUp]
    public void StartMission()
    {
        _picker = new CommsPicker(CommsFixtures.Content(Lines), new SeededRandom(1));
        _feed = new CommsFeed(_picker);
        _feed.StartMission();
        var contract = CommsFixtures.Contract with { Objectives = [Main, Bonus], BonusPerObjective = 100 };
        _mission = new MissionSnapshot
        {
            HealthPercent = 100,
            Objectives = [new ObjectiveStatus("clear", true, ObjectiveProgress.Active), new ObjectiveStatus("crates", false, ObjectiveProgress.Active)]
        };
        _now = new CommsMoment(CommsFixtures.Situation(contract), _mission) { InControl = true, Durability = 300, SecondsLeft = 600 };
    }

    // Feeds the moment at a second, changed by what is given, and returns what is said there.
    private string? Tick(double time, MissionSnapshot? mission = null, CommsMoment? now = null)
    {
        _mission = (mission ?? _mission) with { Time = time };
        _now = (now ?? _now) with { Mission = _mission };
        return _feed.Tick(_now)?.Messages[0].Text;
    }

    private void Deploy() => Tick(0).Should().Be("deployed");

    private static MissionSnapshot Objectives(MissionSnapshot mission, ObjectiveProgress main, ObjectiveProgress bonus) => mission with
    {
        Objectives = [new ObjectiveStatus("clear", true, main), new ObjectiveStatus("crates", false, bonus)]
    };

    [Test]
    public void Tick_RaisesDeployedOnceTheMainUnitIsUnderControlAndThenWhatWasNotedBefore()
    {
        _feed.Note(CommsEvent.EscortMoving);

        Tick(0, now: _now with { InControl = false }).Should().BeNull();
        Tick(5, now: _now with { InControl = true }).Should().Be("deployed");
        Tick(6).Should().Be("escort-moving");
        Tick(7).Should().BeNull();
    }

    [Test]
    public void Tick_SaysWhatANotedEventIsAbout()
    {
        Deploy();
        _feed.Note(CommsEvent.SquadmateLost, s => s with { Squadmate = "Rook" });

        Tick(1).Should().Be("squadmate-lost Rook");
    }

    [Test]
    public void Tick_RaisesTheFirstKillOnly()
    {
        Deploy();
        _feed.Note(CommsEvent.FirstKill, s => s with { Kill = "Badger" });
        _feed.Note(CommsEvent.FirstKill, s => s with { Kill = "Scout" });

        Tick(1).Should().Be("first-kill Badger");
        Tick(2);
        _picker.Log.Count(e => e.Event == CommsEvent.FirstKill).Should().Be(1);
    }

    [Test]
    public void Tick_RaisesTheFirstContactOnceAnEnemyIsNear()
    {
        Deploy();
        var distance = 81.0;
        var near = _now with { NearestEnemy = () => distance };

        Tick(1, now: near).Should().BeNull();
        distance = 80;
        Tick(2, now: near).Should().Be("first-contact");
        Tick(3, now: near).Should().BeNull();
    }

    [Test]
    public void Tick_RaisesObjectivesThatAreCompletedOrFailed()
    {
        Deploy();

        Tick(1, Objectives(_mission, ObjectiveProgress.Active, ObjectiveProgress.Completed)).Should().StartWith("objective-done Crates");
        _picker.StartMission();
        Tick(2, Objectives(_mission, ObjectiveProgress.Failed, ObjectiveProgress.Completed)).Should().Be("objective-failed Clear the town");
        Tick(3).Should().BeNull();
    }

    [Test]
    public void Tick_RaisesTheHullFallingUnderEachThreshold()
    {
        Deploy();

        Tick(1, _mission with { HealthPercent = 50 }).Should().BeNull();
        Tick(2, _mission with { HealthPercent = 49 }).Should().Be("hull-low");
        Tick(3, _mission with { HealthPercent = 60 }).Should().BeNull();
        Tick(4, _mission with { HealthPercent = 45 }).Should().BeNull("it was raised");
        Tick(5, _mission with { HealthPercent = 19 }).Should().Be("hull-critical");
    }

    [Test]
    public void Tick_RaisesOnlyTheLowestThresholdFallenUnder()
    {
        Deploy();

        Tick(1, _mission with { HealthPercent = 10 }).Should().Be("hull-critical");
        Tick(2, _mission with { HealthPercent = 60 });
        Tick(3, _mission with { HealthPercent = 40 }).Should().BeNull();
    }

    [Test]
    public void Tick_KeepsQuietAboutAHullThatDeployedLow()
    {
        Tick(0, _mission with { HealthPercent = 40 }).Should().Be("deployed");

        Tick(1, _mission with { HealthPercent = 39 }).Should().BeNull();
    }

    [Test]
    public void Tick_RaisesTheTimeLimitComingClose()
    {
        Deploy();

        Tick(1, now: _now with { SecondsLeft = 120 }).Should().BeNull();
        Tick(2, now: _now with { SecondsLeft = 119 }).Should().Be("time-short");
    }

    [Test]
    public void Tick_RaisesQuietWhenNothingHappenedForAWhile()
    {
        Deploy();

        Tick(74).Should().BeNull();
        Tick(75).Should().Be("quiet");
        Tick(76).Should().BeNull();
    }

    [TestCase("stir")]
    [TestCase("damage")]
    [TestCase("busy box")]
    [TestCase("noted event")]
    public void Tick_CountsQuietFromTheLastThingThatHappened(string what)
    {
        Deploy();
        Tick(29).Should().BeNull();
        switch (what)
        {
            case "stir":
                _feed.Stir();
                break;
            case "damage":
                _now = _now with { Durability = 290 };
                break;
            case "busy box":
                _now = _now with { BoxBusy = true };
                break;
            case "noted event":
                _feed.Note(CommsEvent.SiteLost);
                break;
        }

        Tick(30);
        Tick(31, now: _now with { BoxBusy = false });

        Tick(104).Should().BeNull();
        Tick(105).Should().Be("quiet");
    }

    [Test]
    public void Tick_SaysTheFailureOverTheLineInTheBoxAndNothingAfterIt()
    {
        Deploy();
        _feed.Note(CommsEvent.Inbound);
        Tick(1, now: _now with { BoxBusy = true });
        _feed.Note(CommsEvent.SiteLost);
        _feed.Note(CommsEvent.Failed);

        Tick(2, Objectives(_mission, ObjectiveProgress.Failed, ObjectiveProgress.Active)).Should().Be("failed");
        _feed.Note(CommsEvent.SquadmateLost, s => s with { Squadmate = "Rook" });
        Tick(3).Should().BeNull();
        Tick(9, now: _now with { BoxBusy = false }).Should().BeNull();
        _picker.Log.Select(e => (e.Event.Name, e.Outcome)).Should().Equal(
            ("deployed", CommsOutcome.Said), ("inbound", CommsOutcome.Over), ("failed", CommsOutcome.Said));
    }

    [Test]
    public void Tick_RaisesAFailureBeforeTheMainUnitIsUnderControl()
    {
        _feed.Note(CommsEvent.Failed);

        Tick(0, now: _now with { InControl = false }).Should().Be("failed");
    }

    [Test]
    public void Tick_SaysNothingOnceEnded()
    {
        Deploy();
        _feed.Note(CommsEvent.Inbound);
        Tick(1, now: _now with { BoxBusy = true });
        _feed.End(1);
        _picker.Log.Last().Should().Be(new CommsLogEntry(1, 1, CommsEvent.Inbound, CommsOutcome.Over, null));
        _feed.Note(CommsEvent.SiteLost);

        Tick(2, Objectives(_mission, ObjectiveProgress.Completed, ObjectiveProgress.Active), _now with { BoxBusy = false }).Should().BeNull();
        _feed.Note(CommsEvent.Failed);
        Tick(3, _mission with { HealthPercent = 10 }).Should().BeNull();
        Tick(4).Should().BeNull();
        _feed.StartMission();
        Deploy();
    }

    [Test]
    public void SituationAt_TakesTheMissionsNumbers()
    {
        var situation = CommsFeed.SituationAt(_now with { SecondsLeft = 119, Mission = _mission with { HealthPercent = 30.2, SquadmatesAlive = 2 } });

        situation.Should().BeEquivalentTo(new { Hull = 31, Squad = 2, Minutes = 1 });
    }

    [TestCase("employer", "militia", true)]
    [TestCase("employer", "nobody", false)]
    [TestCase("hull", "low", false)]
    [TestCase("bonus", "maybe", false)]
    [TestCase("luck", "good", false)]
    public void With_ChangesAKnownKey(string key, string value, bool known) => (CommsFixtures.Situation().With(key, value) != null).Should().Be(known);

    [Test]
    public void With_GivesLinesTheirConditionsAndPlaceholders()
    {
        var content = CommsFixtures.Content("# squadmate-lost\n## squad: -1; difficulty: 6+; standing: Hostile\n- ops: {squadmate} and {unit}.");
        var changes = new Dictionary<string, string>
        {
            ["squad"] = "0", ["difficulty"] = "7", ["standing"] = "Hostile", ["squadmate"] = "Rook", ["unit"] = "Creaker"
        };

        var situation = changes.Aggregate(CommsFixtures.Situation(), (s, c) => s.With(c.Key, c.Value)!);

        content.Candidates(CommsEvent.SquadmateLost, situation).Single().Messages.Single().Text.Should().Be("Rook and Creaker.");
        content.Lines.Single().When.ToString().Should().Be("standing: Hostile; squad: -1; difficulty: 6+");
        CommsCondition.Any.ToString().Should().Be("any");
    }
}
