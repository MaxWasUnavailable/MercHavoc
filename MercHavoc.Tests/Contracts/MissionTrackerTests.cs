using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class MissionTrackerTests
{
    private static readonly ObjectiveOutcomes EveryObjective = new(["Obj_Radar", "Obj_SAM"], []);
    private static readonly ObjectiveOutcomes RequiredOnly = new(["Obj_Radar"], []);
    private static readonly ObjectiveOutcomes BonusOnly = new(["Obj_SAM"], []);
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
    public void RecordExit_WithABonusObjectiveLeftIsCompleted()
    {
        var tracker = new MissionTracker();

        tracker.RecordExit(WithForce, RequiredOnly, MissionEnemies.Cleared);

        tracker.Ending.Should().Be(ContractEnding.Completed);
        tracker.ExitReason.Should().BeNull();
        tracker.ExitCompletes(WithForce, RequiredOnly, () => MissionEnemies.Cleared).Should().BeTrue();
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

    [TestCase(false, true, 0, ExitReason.ObjectivesNotDone, TestName = "RecordExit_WithARequiredObjectiveLeftIsAbandoned")]
    [TestCase(false, false, 1, ExitReason.ObjectivesNotDone, TestName = "RecordExit_WithARequiredObjectiveLeftAndEnemiesIsAbandonedForTheObjective")]
    [TestCase(true, false, 1, ExitReason.EnemiesStillArriving, TestName = "RecordExit_WithEnemiesArrivingIsAbandoned")]
    [TestCase(true, true, 1, ExitReason.EnemiesRemain, TestName = "RecordExit_WithAnEnemyAliveIsAbandoned")]
    public void RecordExit_UnlessTheAreaIsSafeIsAbandoned(bool requiredDone, bool nothingArriving, int alive, ExitReason reason)
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.Completed);
        var enemies = new MissionEnemies(nothingArriving ? [] : ["sector 'Sector_0'"], alive);

        tracker.RecordExit(WithForce, requiredDone ? RequiredOnly : BonusOnly, enemies);

        tracker.Ending.Should().Be(ContractEnding.Withdrawn);
        tracker.ExitReason.Should().Be(reason);
    }

    [TestCase(true, ExitReason.ExtractionRequired, TestName = "RecordExit_WithoutAForceIsAbandonedForTheExtraction")]
    [TestCase(false, ExitReason.ObjectivesNotDone, TestName = "RecordExit_WithoutAForceAndARequiredObjectiveLeftIsAbandonedForTheObjective")]
    public void RecordExit_WithoutAForceIsAbandoned(bool requiredDone, ExitReason reason)
    {
        var tracker = new MissionTracker();
        tracker.Record(ContractEnding.Completed);

        tracker.RecordExit(ContractFixtures.Contract(), requiredDone ? RequiredOnly : BonusOnly, MissionEnemies.Cleared);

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

    [Test]
    public void RecordExit_WithTheShareOpenIsAbandoned()
    {
        var tracker = new MissionTracker();

        tracker.RecordExit(WithRest, BonusOnly, MissionEnemies.Cleared);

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
    public void ExitCompletes_ReadsNoEnemiesWhileARequiredObjectiveIsLeft()
    {
        var read = false;

        new MissionTracker().ExitCompletes(WithForce, BonusOnly, () =>
        {
            read = true;
            return MissionEnemies.Cleared;
        }).Should().BeFalse();

        read.Should().BeFalse();
    }
}
