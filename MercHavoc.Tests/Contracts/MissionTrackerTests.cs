using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class MissionTrackerTests
{
    private static readonly ObjectiveOutcomes EveryObjective = new(["Obj_Radar", "Obj_SAM"], []);
    private static readonly ObjectiveOutcomes RequiredOnly = new(["Obj_Radar"], []);
    private static readonly Contract WithForce = ContractFixtures.Contract() with { Force = ForceFixtures.Force() };

    // Obj_Radar, Obj_SAM and the pieces beyond a share of Obj_Radar, which no outcome lists as done.
    private static readonly Contract WithRest = WithForce with
    {
        Objectives =
        [
            ..WithForce.Objectives,
            new ContractObjective("rest", "Destroy more", false, ObjectiveSpec.Beyond(new RestTerms("Obj_Radar", new ObjectiveShare(8, 5))))
        ]
    };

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
    public void RecordExit_WithEveryObjectiveDoneAndTheAreaSafeIsCompleted()
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.Completed);

        tracker.RecordExit(WithForce, EveryObjective, MissionEnemies.Cleared);

        tracker.Ending.Should().Be(ContractEnding.Completed);
        tracker.ExitReason.Should().BeNull();
    }

    [Test]
    public void RecordExit_WithOnlyAHiddenObjectiveLeftIsCompleted()
    {
        var tracker = new MissionTracker();
        var hidden = new ContractObjective("last", "Pick up the box", false, null) { Stage = 2, Hidden = true };

        tracker.RecordExit(WithForce with { Objectives = [..WithForce.Objectives, hidden] }, EveryObjective, MissionEnemies.Cleared);

        tracker.Ending.Should().Be(ContractEnding.Completed);
    }

    [Test]
    public void RecordExit_WithAFailedBonusObjectiveIsCompleted()
    {
        var tracker = new MissionTracker();

        tracker.RecordExit(WithForce, new ObjectiveOutcomes(["Obj_Radar"], ["Obj_SAM"]), MissionEnemies.Cleared);

        tracker.Ending.Should().Be(ContractEnding.Completed);
    }

    [Test]
    public void RecordExit_WithAFailedRequiredObjectiveIsAbandoned()
    {
        var tracker = new MissionTracker();

        tracker.RecordExit(WithForce, new ObjectiveOutcomes(["Obj_SAM"], ["Obj_Radar"]), MissionEnemies.Cleared);

        tracker.Ending.Should().Be(ContractEnding.Withdrawn);
        tracker.ExitReason.Should().Be(ExitReason.ObjectivesNotDone);
    }

    [Test]
    public void RecordExit_KeepsAFailureRecordedBefore()
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.UnitLost);

        tracker.RecordExit(WithForce, EveryObjective, MissionEnemies.Cleared);

        tracker.Ending.Should().Be(ContractEnding.UnitLost);
        tracker.ExitReason.Should().BeNull();
    }

    [TestCase(false, true, 0, ExitReason.ObjectivesNotDone, TestName = "RecordExit_WithABonusObjectiveLeftIsAbandoned")]
    [TestCase(false, false, 1, ExitReason.ObjectivesNotDone, TestName = "RecordExit_WithObjectivesLeftAndEnemiesIsAbandonedForTheObjectives")]
    [TestCase(true, false, 1, ExitReason.EnemiesStillArriving, TestName = "RecordExit_WithEnemiesArrivingIsAbandoned")]
    [TestCase(true, true, 1, ExitReason.EnemiesRemain, TestName = "RecordExit_WithAnEnemyAliveIsAbandoned")]
    public void RecordExit_UnlessTheAreaIsSafeIsAbandoned(bool bonusDone, bool nothingArriving, int alive, ExitReason reason)
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.Completed);
        var enemies = new MissionEnemies(nothingArriving ? [] : ["sector 'Sector_0'"], alive);

        tracker.RecordExit(WithForce, bonusDone ? EveryObjective : RequiredOnly, enemies);

        tracker.Ending.Should().Be(ContractEnding.Withdrawn);
        tracker.ExitReason.Should().Be(reason);
    }

    [TestCase(true, ExitReason.ExtractionRequired, TestName = "RecordExit_WithoutAForceIsAbandonedForTheExtraction")]
    [TestCase(false, ExitReason.ObjectivesNotDone, TestName = "RecordExit_WithoutAForceAndObjectivesLeftIsAbandonedForTheObjectives")]
    public void RecordExit_WithoutAForceIsAbandoned(bool bonusDone, ExitReason reason)
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.Completed);

        tracker.RecordExit(ContractFixtures.Contract(), bonusDone ? EveryObjective : RequiredOnly, MissionEnemies.Cleared);

        tracker.Ending.Should().Be(ContractEnding.Withdrawn);
        tracker.ExitReason.Should().Be(reason);
    }

    [Test]
    public void RecordExit_WithOnlyThePiecesBeyondAShareOpenIsCompleted()
    {
        var tracker = new MissionTracker();

        tracker.RecordExit(WithRest, EveryObjective, MissionEnemies.Cleared);

        tracker.Ending.Should().Be(ContractEnding.Completed);
        tracker.ExitReason.Should().BeNull();
        tracker.ExitCompletes(WithRest, EveryObjective, () => MissionEnemies.Cleared).Should().BeTrue();
    }

    [Test]
    public void RecordExit_WithThePiecesOpenAndAnEnemyAliveIsAbandonedForTheEnemies()
    {
        var tracker = new MissionTracker();

        tracker.RecordExit(WithRest, EveryObjective, new MissionEnemies([], 1));

        tracker.Ending.Should().Be(ContractEnding.Withdrawn);
        tracker.ExitReason.Should().Be(ExitReason.EnemiesRemain);
    }

    [TestCase(true, TestName = "RecordExit_WithThePiecesAndABonusOpenIsAbandoned")]
    [TestCase(false, TestName = "RecordExit_WithThePiecesAndTheShareOpenIsAbandoned")]
    public void RecordExit_WithMoreThanThePiecesOpenIsAbandoned(bool shareDone)
    {
        var tracker = new MissionTracker();

        tracker.RecordExit(WithRest, shareDone ? RequiredOnly : new ObjectiveOutcomes(["Obj_SAM"], []), MissionEnemies.Cleared);

        tracker.Ending.Should().Be(ContractEnding.Withdrawn);
        tracker.ExitReason.Should().Be(ExitReason.ObjectivesNotDone);
    }

    [Test]
    public void ExitCompletes_WithEveryObjectiveDoneAndTheAreaSafe()
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.Completed);

        tracker.ExitCompletes(WithForce, EveryObjective, () => MissionEnemies.Cleared).Should().BeTrue();
        tracker.Ending.Should().Be(ContractEnding.Completed);
        tracker.ExitReason.Should().BeNull();
    }

    [Test]
    public void ExitCompletes_NotWithEnemiesArriving()
    {
        new MissionTracker().ExitCompletes(WithForce, EveryObjective, () => new MissionEnemies(["force reinforcement 'strike'"], 0))
            .Should().BeFalse();
    }

    [Test]
    public void ExitCompletes_NotWithAnEnemyAlive()
    {
        new MissionTracker().ExitCompletes(WithForce, EveryObjective, () => new MissionEnemies([], 1)).Should().BeFalse();
    }

    [Test]
    public void ExitCompletes_NotAfterAFailure()
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.UnitLost);

        tracker.ExitCompletes(WithForce, EveryObjective, () => MissionEnemies.Cleared).Should().BeFalse();
    }

    [Test]
    public void ExitCompletes_ReadsNoEnemiesWhileObjectivesAreLeft()
    {
        var read = false;

        new MissionTracker().ExitCompletes(WithForce, RequiredOnly, () =>
        {
            read = true;
            return MissionEnemies.Cleared;
        }).Should().BeFalse();

        read.Should().BeFalse();
    }
}
