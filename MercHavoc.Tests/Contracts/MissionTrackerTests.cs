using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class MissionTrackerTests
{
    private static readonly string[] EveryObjective = ["Obj_Radar", "Obj_SAM"];
    private static readonly string[] RequiredOnly = ["Obj_Radar"];

    [Test]
    public void Report_KeepsTheFirstEnding()
    {
        var tracker = new MissionTracker();

        tracker.Record(ContractEnding.TimeLimitExpired);
        tracker.Record(ContractEnding.ObjectiveFailed);

        tracker.Report(2).Should().Be(new MissionReport(ContractEnding.TimeLimitExpired, 2));
    }

    [Test]
    public void Report_WithoutAnEndingIsAbandoned()
    {
        new MissionTracker().Report(0).Ending.Should().Be(ContractEnding.Withdrawn);
    }

    [Test]
    public void RecordExit_WithEveryObjectiveDoneAndFiniteEnemiesIsCompleted()
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.Completed);

        tracker.RecordExit(ContractFixtures.Contract(), EveryObjective, MissionSpawns.None);

        tracker.Ending.Should().Be(ContractEnding.Completed);
        tracker.ExitReason.Should().BeNull();
    }

    [Test]
    public void RecordExit_KeepsAFailureRecordedBefore()
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.UnitLost);

        tracker.RecordExit(ContractFixtures.Contract(), EveryObjective, MissionSpawns.None);

        tracker.Ending.Should().Be(ContractEnding.UnitLost);
        tracker.ExitReason.Should().BeNull();
    }

    [TestCase(false, true, ExitReason.ObjectivesNotDone, TestName = "RecordExit_WithABonusObjectiveLeftIsAbandoned")]
    [TestCase(false, false, ExitReason.ObjectivesNotDone, TestName = "RecordExit_WithObjectivesLeftAndOngoingSpawnsIsAbandonedForTheObjectives")]
    [TestCase(true, false, ExitReason.EnemiesStillArriving, TestName = "RecordExit_WithOngoingSpawnsIsAbandoned")]
    public void RecordExit_UnlessTheAreaIsSafeIsAbandoned(bool bonusDone, bool enemiesFinite, ExitReason reason)
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.Completed);
        var spawns = enemiesFinite ? MissionSpawns.None : new MissionSpawns(["sector 'Sector_0'"]);

        tracker.RecordExit(ContractFixtures.Contract(), bonusDone ? EveryObjective : RequiredOnly, spawns);

        tracker.Ending.Should().Be(ContractEnding.Withdrawn);
        tracker.ExitReason.Should().Be(reason);
    }
}
