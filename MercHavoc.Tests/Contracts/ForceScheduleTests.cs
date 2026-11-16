using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ForceScheduleTests
{
    private static readonly ObjectiveStatus Radar = new("Obj_Radar", true, ObjectiveProgress.Active);
    private static readonly ObjectiveStatus Sam = new("Obj_Sam", true, ObjectiveProgress.Active);
    private static readonly ObjectiveStatus Cache = new("Obj_Cache", false, ObjectiveProgress.Active);

    [Test]
    public void AfterSeconds_FiresOnce_AndSpawnsAfterTheDelay()
    {
        var schedule = Schedule(When(ForceTriggerKind.AfterSeconds, 60), delay: 10);

        schedule.Tick(At(59)).Fired.Should().BeEmpty();
        var fired = schedule.Tick(At(60));
        fired.Fired.Should().ContainSingle();
        fired.Due.Should().BeEmpty();
        schedule.Pending.Should().ContainSingle().Which.At.Should().Be(70);
        schedule.Armed.Should().BeTrue("its spawn is pending");

        schedule.Tick(At(70)).Due.Should().ContainSingle();
        schedule.Tick(At(500)).Fired.Should().BeEmpty();
        schedule.Armed.Should().BeFalse();
    }

    [Test]
    public void EverySeconds_FiresEachInterval_AsManyTimesAsItFires()
    {
        var schedule = Schedule(When(ForceTriggerKind.EverySeconds, 30), times: 2);

        schedule.Tick(At(0)).Due.Should().BeEmpty();
        schedule.Tick(At(29)).Due.Should().BeEmpty();
        schedule.Tick(At(30)).Due.Should().ContainSingle();
        schedule.Tick(At(59)).Due.Should().BeEmpty();
        schedule.Tick(At(60)).Due.Should().ContainSingle();
        schedule.Tick(At(90)).Due.Should().BeEmpty();
        schedule.Armed.Should().BeFalse();
    }

    [Test]
    public void EverySeconds_Forever_KeepsFiringAndStaysArmed()
    {
        var schedule = Schedule(When(ForceTriggerKind.EverySeconds, 30), times: null);

        Enumerable.Range(0, 21).Sum(i => schedule.Tick(At(i * 30)).Due.Count).Should().Be(20);
        schedule.Armed.Should().BeTrue();
    }

    [Test]
    public void EverySeconds_CountsFromTheFirstTick_AndFiresEachIntervalPassedSinceTheLast()
    {
        var schedule = Schedule(When(ForceTriggerKind.EverySeconds, 30), times: null);

        schedule.Tick(At(40)).Due.Should().BeEmpty("the schedule started at 40s, not at the level load");
        schedule.Tick(At(69)).Due.Should().BeEmpty();
        schedule.Tick(At(70)).Due.Should().ContainSingle();
        schedule.Tick(At(130)).Due.Should().HaveCount(2);
    }

    [Test]
    public void ObjectiveCompleted_ById_FiresOnceWhenThatObjectiveCompletes()
    {
        var schedule = Schedule(When(ForceTriggerKind.ObjectiveCompleted, objective: "Obj_Radar"));

        schedule.Tick(At(1, Sam with { Progress = ObjectiveProgress.Completed }, Radar)).Fired.Should().BeEmpty();
        schedule.Armed.Should().BeTrue();
        schedule.Tick(At(2, Radar with { Progress = ObjectiveProgress.Completed })).Due.Should().ContainSingle();
        schedule.Tick(At(3, Radar with { Progress = ObjectiveProgress.Completed })).Due.Should().BeEmpty();
        schedule.Armed.Should().BeFalse();
    }

    [Test]
    public void ObjectiveCompleted_Required_FiresPerRequiredCompletion_NotForBonusOnes()
    {
        var schedule = Schedule(When(ForceTriggerKind.ObjectiveCompleted, objective: ForceTrigger.Required), times: null);

        schedule.Tick(At(1, Radar, Sam, Cache)).Due.Should().BeEmpty();
        schedule.Tick(At(2, Radar, Sam, Cache with { Progress = ObjectiveProgress.Completed })).Due.Should().BeEmpty();
        schedule.Tick(At(3, Radar with { Progress = ObjectiveProgress.Completed }, Sam, Cache)).Due.Should().ContainSingle();
        schedule.Armed.Should().BeTrue("a required objective is still open");

        schedule.Tick(At(4, Radar with { Progress = ObjectiveProgress.Completed }, Sam with { Progress = ObjectiveProgress.Completed }, Cache))
            .Due.Should().ContainSingle();
        schedule.Armed.Should().BeFalse("no required objective is left open");
    }

    [Test]
    public void ObjectiveCompleted_Any_FiresForEachCompletionInATick_UpToItsTimes()
    {
        var schedule = Schedule(When(ForceTriggerKind.ObjectiveCompleted, objective: ForceTrigger.Any), times: 2);
        var completed = new[] { Radar, Sam, Cache }.Select(o => o with { Progress = ObjectiveProgress.Completed }).ToArray();

        schedule.Tick(At(1, completed)).Due.Should().HaveCount(2);
        schedule.Armed.Should().BeFalse();
    }

    [Test]
    public void ObjectiveFailed_ById_Fires_AndACompletedObjectiveDisarmsIt()
    {
        var failing = Schedule(When(ForceTriggerKind.ObjectiveFailed, objective: "Obj_Radar"));
        failing.Tick(At(1, Radar with { Progress = ObjectiveProgress.Failed })).Due.Should().ContainSingle();

        var completing = Schedule(When(ForceTriggerKind.ObjectiveFailed, objective: "Obj_Radar"));
        completing.Tick(At(1, Radar with { Progress = ObjectiveProgress.Completed })).Due.Should().BeEmpty();
        completing.Armed.Should().BeFalse("the objective can no longer fail");
    }

    [Test]
    public void ObjectiveGroup_FiresWhenTheGroupStarts()
    {
        var schedule = Schedule(When(ForceTriggerKind.ObjectiveGroup, 2), groups: 3);

        schedule.Tick(At(1) with { Group = 1 }).Due.Should().BeEmpty();
        schedule.Tick(At(2) with { Group = 2 }).Due.Should().ContainSingle();
        schedule.Tick(At(3) with { Group = 3 }).Due.Should().BeEmpty();
    }

    [Test]
    public void ObjectiveGroup_FiresWhenATickSkipsPastIt()
    {
        var schedule = Schedule(When(ForceTriggerKind.ObjectiveGroup, 2), groups: 3);

        schedule.Tick(At(1) with { Group = 1 }).Due.Should().BeEmpty();
        schedule.Tick(At(2) with { Group = 3 }).Due.Should().ContainSingle();
    }

    [Test]
    public void ObjectiveGroup_OfTheLastGroup_IsKept()
    {
        var schedule = Schedule(When(ForceTriggerKind.ObjectiveGroup, 2), groups: 2);

        schedule.Dropped.Should().BeEmpty();
        schedule.Armed.Should().BeTrue();
    }

    [Test]
    public void ObjectiveGroup_AboveTheContractsGroups_IsDropped()
    {
        var schedule = Schedule(When(ForceTriggerKind.ObjectiveGroup, 3), groups: 2);

        schedule.Dropped.Should().ContainSingle();
        schedule.Armed.Should().BeFalse();
        schedule.Tick(At(1) with { Group = 3 }).Due.Should().BeEmpty();
    }

    [Test]
    public void ExtractionAvailable_FiresOnceWhenTheExtractionOpens()
    {
        var schedule = Schedule(When(ForceTriggerKind.ExtractionAvailable));

        schedule.Tick(At(1)).Due.Should().BeEmpty();
        schedule.Tick(At(2) with { ExtractionAvailable = true }).Due.Should().ContainSingle();
        schedule.Tick(At(3)).Due.Should().BeEmpty();
        schedule.Tick(At(4) with { ExtractionAvailable = true }).Due.Should().BeEmpty();
    }

    [Test]
    public void NearExtraction_FiresOnEntering_AndAgainOnlyAfterLeaving()
    {
        var schedule = Schedule(When(ForceTriggerKind.NearExtraction, 150), times: 2);

        schedule.Tick(At(1)).Due.Should().BeEmpty();
        schedule.Tick(At(2) with { ExtractionDistance = 200 }).Due.Should().BeEmpty();
        schedule.Tick(At(3) with { ExtractionDistance = 150 }).Due.Should().ContainSingle();
        schedule.Tick(At(4) with { ExtractionDistance = 100 }).Due.Should().BeEmpty();
        schedule.Tick(At(5) with { ExtractionDistance = 160 }).Due.Should().BeEmpty();
        schedule.Tick(At(6) with { ExtractionDistance = 120 }).Due.Should().ContainSingle();
    }

    [Test]
    public void EnemiesAtMost_FiresOncePerDrop_UpToItsTimes_AlsoWhenTrueAtTheFirstTick()
    {
        var schedule = Schedule(When(ForceTriggerKind.EnemiesAtMost, 2), times: 2);

        schedule.Tick(At(1) with { Enemies = 1 }).Due.Should().ContainSingle();
        schedule.Tick(At(2) with { Enemies = 0 }).Due.Should().BeEmpty();
        schedule.Tick(At(3) with { Enemies = 5 }).Due.Should().BeEmpty();
        schedule.Tick(At(4) with { Enemies = 2 }).Due.Should().ContainSingle();
        schedule.Tick(At(5) with { Enemies = 5 }).Due.Should().BeEmpty();
        schedule.Tick(At(6) with { Enemies = 0 }).Due.Should().BeEmpty();
        schedule.Armed.Should().BeFalse();
    }

    [Test]
    public void EnemiesAtMost_WaitingForMoreEnemies_IsNotArmedOnItsOwn()
    {
        var schedule = Schedule(When(ForceTriggerKind.EnemiesAtMost, 2), times: 3);

        schedule.Tick(At(1) with { Enemies = 1 });
        schedule.Armed.Should().BeFalse("it fires again only once other enemies come in and the count rises past 2");
        schedule.Tick(At(2) with { Enemies = 4 });
        schedule.Armed.Should().BeTrue();
    }

    [Test]
    public void ForceDestroyedPercent_CountsTheUnitsTheForceFielded()
    {
        var schedule = Schedule(When(ForceTriggerKind.ForceDestroyedPercent, 50));

        schedule.Tick(At(1)).Due.Should().BeEmpty("nothing is fielded yet");
        schedule.Tick(At(2) with { ForceFielded = 4, ForceDestroyed = 1 }).Due.Should().BeEmpty();
        schedule.Tick(At(3) with { ForceFielded = 4, ForceDestroyed = 2 }).Due.Should().ContainSingle();
    }

    [Test]
    public void ForceDestroyedPercent_FiredAndStillTrue_IsNotArmedUntilMoreUnitsComeIn()
    {
        var schedule = Schedule(When(ForceTriggerKind.ForceDestroyedPercent, 50), times: 2);

        schedule.Tick(At(1) with { ForceFielded = 4, ForceDestroyed = 4 });
        schedule.Armed.Should().BeFalse();
        schedule.Tick(At(2) with { ForceFielded = 10, ForceDestroyed = 4 });
        schedule.Armed.Should().BeTrue();
    }

    [Test]
    public void UnitHealthBelowPercent_FiresWhenThePlayersUnitDropsBelow()
    {
        var schedule = Schedule(When(ForceTriggerKind.UnitHealthBelowPercent, 50));

        schedule.Tick(At(1) with { HealthPercent = 50 }).Due.Should().BeEmpty();
        schedule.Tick(At(2) with { HealthPercent = 49 }).Due.Should().ContainSingle();
    }

    [Test]
    public void UnitHealthBelowPercent_IsArmedOnlyWhileEnemiesAreLeft()
    {
        var schedule = Schedule(When(ForceTriggerKind.UnitHealthBelowPercent, 50));

        schedule.Tick(At(1) with { HealthPercent = 80, Enemies = 3 });
        schedule.Armed.Should().BeTrue();
        schedule.Tick(At(2) with { HealthPercent = 80 });
        schedule.Armed.Should().BeFalse("no enemy is left to damage the player's unit");
    }

    [Test]
    public void LancemateLost_FiresPerLoss_AndIsNotArmedWithoutLancematesLeft()
    {
        var schedule = Schedule(When(ForceTriggerKind.LancemateLost), times: null);

        schedule.Tick(At(1) with { LancematesAlive = 2, Enemies = 3 }).Due.Should().BeEmpty();
        schedule.Tick(At(2) with { LancematesAlive = 1, LancematesLost = 1, Enemies = 3 }).Due.Should().ContainSingle();
        schedule.Armed.Should().BeTrue();
        schedule.Tick(At(3) with { LancematesLost = 2, Enemies = 3 }).Due.Should().ContainSingle();
        schedule.Armed.Should().BeFalse();
    }

    [Test]
    public void LancemateLost_FiresForEachLossInATick_AndIsNotArmedWithoutEnemies()
    {
        var schedule = Schedule(When(ForceTriggerKind.LancemateLost), times: null);

        schedule.Tick(At(1) with { LancematesAlive = 3, Enemies = 2 });
        schedule.Tick(At(2) with { LancematesAlive = 1, LancematesLost = 2, Enemies = 2 }).Due.Should().HaveCount(2);
        schedule.Tick(At(3) with { LancematesAlive = 1, LancematesLost = 2 });
        schedule.Armed.Should().BeFalse("no enemy is left to destroy the last lancemate");
    }

    [Test]
    public void Armed_BeforeTheFirstTick_WhileAnyReinforcementCanFire()
    {
        Schedule(When(ForceTriggerKind.ObjectiveCompleted, objective: "Obj_Radar")).Armed.Should().BeTrue();
        new ForceSchedule([], 1).Armed.Should().BeFalse();
    }

    private static ForceTrigger When(ForceTriggerKind kind, double value = 0, string? objective = null) => new(kind, value, objective);

    private static ForceSchedule Schedule(ForceTrigger when, int? times = 1, double delay = 0, int groups = 1) =>
        new([new ForceReinforcement(ForceFixtures.Spawn(), when, times, delay)], groups);

    private static MissionSnapshot At(double time, params ObjectiveStatus[] objectives) =>
        new() { Time = time, Objectives = objectives };
}
