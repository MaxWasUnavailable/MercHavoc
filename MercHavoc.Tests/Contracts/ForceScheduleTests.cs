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
    public void ObjectiveTaken_FiresAsTheCargoIsPickedUp_NotAgainAtTheDelivery()
    {
        var cargo = new ObjectiveStatus("cargo", true, ObjectiveProgress.Active) { PickedUp = false };
        var schedule = Schedule(When(ForceTriggerKind.ObjectiveTaken, objective: "cargo"), times: null);

        schedule.Tick(At(1, Radar, cargo)).Fired.Should().BeEmpty();
        schedule.Armed.Should().BeTrue();
        schedule.Tick(At(2, Radar, cargo with { PickedUp = true })).Fired.Should().ContainSingle();
        schedule.Armed.Should().BeFalse("nothing is left to take");
        schedule.Tick(At(3, Radar, cargo with { PickedUp = true, Progress = ObjectiveProgress.Completed })).Fired.Should().BeEmpty();
    }

    [Test]
    public void ObjectiveTaken_Required_FiresOnceForTheFirstOfSeveral_WhateverTheirKind()
    {
        var cargo = new ObjectiveStatus("cargo", true, ObjectiveProgress.Active) { PickedUp = false };
        var bonusCargo = new ObjectiveStatus("extra", false, ObjectiveProgress.Active) { PickedUp = true };
        var schedule = Schedule(When(ForceTriggerKind.ObjectiveTaken, objective: ForceTrigger.Required));

        schedule.Tick(At(1, Radar, cargo, bonusCargo)).Fired.Should().BeEmpty("the bonus cargo isn't required");
        schedule.Tick(At(2, Radar with { Progress = ObjectiveProgress.Completed }, cargo, bonusCargo)).Fired.Should().ContainSingle();
        schedule.Tick(At(3, Radar with { Progress = ObjectiveProgress.Completed }, cargo with { PickedUp = true }, bonusCargo)).Fired.Should().BeEmpty();
        schedule.Armed.Should().BeFalse();
    }

    [Test]
    public void Contact_FiresOnTheFirstCombatOrLoss_AndWaitsOnlyWhileTheForceLives()
    {
        var met = Schedule(When(ForceTriggerKind.Contact));
        var ambushed = Schedule(When(ForceTriggerKind.Contact));
        var withdrawn = Schedule(When(ForceTriggerKind.Contact));

        met.Tick(At(1) with { ForceLiving = 4 }).Fired.Should().BeEmpty();
        met.Armed.Should().BeTrue();
        met.Tick(At(2) with { ForceLiving = 4, Contact = true }).Fired.Should().ContainSingle();
        met.Tick(At(3) with { ForceLiving = 4 }).Fired.Should().BeEmpty();
        ambushed.Tick(At(1) with { ForceLiving = 3, ForceDestroyed = 1 }).Fired.Should().ContainSingle();
        withdrawn.Tick(At(1));
        withdrawn.Armed.Should().BeFalse();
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
    public void SquadmateLost_FiresPerLoss_AndIsNotArmedWithoutSquadmatesLeft()
    {
        var schedule = Schedule(When(ForceTriggerKind.SquadmateLost), times: null);

        schedule.Tick(At(1) with { SquadmatesAlive = 2, Enemies = 3 }).Due.Should().BeEmpty();
        schedule.Tick(At(2) with { SquadmatesAlive = 1, SquadmatesLost = 1, Enemies = 3 }).Due.Should().ContainSingle();
        schedule.Armed.Should().BeTrue();
        schedule.Tick(At(3) with { SquadmatesLost = 2, Enemies = 3 }).Due.Should().ContainSingle();
        schedule.Armed.Should().BeFalse();
    }

    [Test]
    public void SquadmateLost_FiresForEachLossInATick_AndIsNotArmedWithoutEnemies()
    {
        var schedule = Schedule(When(ForceTriggerKind.SquadmateLost), times: null);

        schedule.Tick(At(1) with { SquadmatesAlive = 3, Enemies = 2 });
        schedule.Tick(At(2) with { SquadmatesAlive = 1, SquadmatesLost = 2, Enemies = 2 }).Due.Should().HaveCount(2);
        schedule.Tick(At(3) with { SquadmatesAlive = 1, SquadmatesLost = 2 });
        schedule.Armed.Should().BeFalse("no enemy is left to destroy the last squadmate");
    }

    [Test]
    public void Armed_BeforeTheFirstTick_WhileAnyReinforcementCanFire()
    {
        Schedule(When(ForceTriggerKind.ObjectiveCompleted, objective: "Obj_Radar")).Armed.Should().BeTrue();
        new ForceSchedule([], 1).Armed.Should().BeFalse();
    }

    [Test]
    public void LivingCap_HoldsADueSpawnWithoutRoom_AndFiresItOnceRoomFrees()
    {
        var schedule = Schedule(When(ForceTriggerKind.AfterSeconds, 10), cap: 10);

        var held = schedule.Tick(At(10) with { ForceLiving = 9 });
        held.Fired.Should().ContainSingle();
        held.Due.Should().BeEmpty("9 alive plus the spawn's 2 pass the cap of 10");
        held.NewlyHeld.Should().ContainSingle();
        schedule.Held.Should().ContainSingle();

        schedule.Tick(At(11) with { ForceLiving = 9 }).NewlyHeld.Should().BeEmpty("it was held already");
        schedule.Tick(At(12) with { ForceLiving = 8 }).Due.Should().ContainSingle();
        schedule.Held.Should().BeEmpty();
        schedule.Pending.Should().BeEmpty();
    }

    [Test]
    public void LivingCap_KeepsTheScheduleArmedWhileASpawnIsHeld()
    {
        var schedule = Schedule(When(ForceTriggerKind.AfterSeconds, 10), cap: 10);

        schedule.Tick(At(10) with { ForceLiving = 10 });

        schedule.Armed.Should().BeTrue("the held spawn is still to come");
        schedule.Tick(At(500) with { ForceLiving = 10 });
        schedule.Armed.Should().BeTrue();
        schedule.Tick(At(501) with { ForceLiving = 0 });
        schedule.Armed.Should().BeFalse();
    }

    [Test]
    public void LivingCap_DoesNotHoldASpawnThatFits()
    {
        var schedule = Schedule(When(ForceTriggerKind.AfterSeconds, 10), cap: 10);

        var tick = schedule.Tick(At(10) with { ForceLiving = 8 });

        tick.Due.Should().ContainSingle("8 alive plus the spawn's 2 reach the cap exactly");
        tick.NewlyHeld.Should().BeEmpty();
        schedule.Held.Should().BeEmpty();
    }

    [Test]
    public void LivingCap_CountsTheSpawnsReleasedInTheSameTick_AndKeepsTheirOrder()
    {
        var schedule = Schedule(When(ForceTriggerKind.EverySeconds, 10), times: null, cap: 5);
        schedule.Tick(At(0));

        var tick = schedule.Tick(At(30) with { ForceLiving = 0 });

        tick.Due.Should().HaveCount(2, "two spawns of 2 fit under 5, the third doesn't");
        tick.NewlyHeld.Should().ContainSingle();
    }

    [Test]
    public void LivingCap_KeepsOneHeldSpawnPerReinforcement_HoweverLongItIsHeld()
    {
        var schedule = Schedule(When(ForceTriggerKind.EverySeconds, 30), times: null, cap: 10);
        schedule.Tick(At(0));

        for (var time = 30; time <= 600; time += 30)
            schedule.Tick(At(time) with { ForceLiving = 9 });

        schedule.Held.Should().ContainSingle();
        schedule.Pending.Should().ContainSingle();
    }

    [Test]
    public void LivingCap_CountsTheIntervalAgainFromTheHeldSpawnGoing()
    {
        var schedule = Schedule(When(ForceTriggerKind.EverySeconds, 30), times: null, cap: 10);
        schedule.Tick(At(0));
        for (var time = 30; time <= 300; time += 30)
            schedule.Tick(At(time) with { ForceLiving = 9 });

        schedule.Tick(At(301)).Due.Should().ContainSingle();
        schedule.Tick(At(330)).Due.Should().BeEmpty("the next one is due 30s after the held spawn went");
        schedule.Tick(At(331)).Due.Should().ContainSingle();
        schedule.Held.Should().BeEmpty();
    }

    [Test]
    public void LivingCap_DoesNotUseUpTheTimesOfSkippedOccurrences()
    {
        var schedule = Schedule(When(ForceTriggerKind.EverySeconds, 30), times: 2, cap: 10);
        schedule.Tick(At(0));
        for (var time = 30; time <= 300; time += 30)
            schedule.Tick(At(time) with { ForceLiving = 9 });

        var spawned = schedule.Tick(At(301)).Due.Count;
        spawned += Enumerable.Range(302, 200).Sum(time => schedule.Tick(At(time)).Due.Count);

        spawned.Should().Be(2, "it fires its full count over time");
        schedule.Armed.Should().BeFalse();
    }

    [Test]
    public void LivingCap_LetsASpawnLargerThanTheCapFireOnceNoneIsAlive()
    {
        var schedule = Schedule(When(ForceTriggerKind.AfterSeconds, 10), cap: 1);

        schedule.Tick(At(10) with { ForceLiving = 1 }).Due.Should().BeEmpty();
        schedule.Tick(At(11) with { ForceLiving = 0 }).Due.Should().ContainSingle();
    }

    [Test]
    public void LivingCap_CountsTheAllies_ButHoldsNothingForThemAlone()
    {
        var schedule = Schedule(When(ForceTriggerKind.AfterSeconds, 10), cap: 4);

        schedule.Tick(At(10) with { ForceLiving = 1, AlliesLiving = 3 }).Due.Should().BeEmpty();
        schedule.Tick(At(11) with { ForceLiving = 0, AlliesLiving = 3 }).Due.Should().ContainSingle();
    }

    private static ForceTrigger When(ForceTriggerKind kind, double value = 0, string? objective = null) => new(kind, value, objective);

    private static ForceSchedule Schedule(ForceTrigger when, int? times = 1, double delay = 0, int groups = 1, int? cap = null) =>
        new([new ForceReinforcement(ForceFixtures.Spawn(), when, times, delay, null)], groups, cap == null ? null : new LivingCap(cap.Value));

    private static MissionSnapshot At(double time, params ObjectiveStatus[] objectives) =>
        new() { Time = time, Objectives = objectives };
}
