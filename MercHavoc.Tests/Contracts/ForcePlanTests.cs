using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ForcePlanTests
{
    private static readonly IReadOnlyCollection<string> Loaded = ["Haven_Defense_Constable", "Haven_Reinforcement_Peacekeeper"];

    private static int Score(string group) => group == "Haven_Defense_Constable" ? 3 : 5;

    [Test]
    public void MaxScore_CountsEveryCopyAndLifeTheForceCanField()
    {
        var force = ForceFixtures.Force(times: 2, respawn: new ForceRespawn(1, 30));

        // Start: 2 copies x 2 lives x 3; reinforcement: 2 times x 2 copies x 3.
        force.MaxScore(Score).Should().Be(24);
    }

    [Test]
    public void MaxScore_NullWhenTheForceIsntFinite()
    {
        ForceFixtures.Force(times: null).MaxScore(Score).Should().BeNull();
        ForceFixtures.Force(ambient: true).MaxScore(Score).Should().BeNull();
    }

    [Test]
    public void GroupNames_ListsEachGroupOnce()
    {
        var force = ForceFixtures.Force() with
        {
            Reinforcements = [new ForceReinforcement(new ForceSpawn("heavy", ["Haven_Reinforcement_Peacekeeper", "Haven_Defense_Constable"], 1,
                ForcePlacement.Sectors, ForceOrder.Hunt), new ForceTrigger(ForceTriggerKind.AfterSeconds, 60), 1, 0)]
        };

        force.GroupNames.Should().Equal("Haven_Defense_Constable", "Haven_Reinforcement_Peacekeeper");
    }

    [Test]
    public void For_FieldsAFiniteForceInsteadOfTheMapsSpawning()
    {
        var plan = ForcePlan.For(ForceFixtures.Force(), Loaded, Score, quota: 12);

        plan.Mode.Should().Be(ForceMode.Fielded);
        plan.ReplacesMapSpawning.Should().BeTrue();
        plan.Reason.Should().BeNull();
    }

    [Test]
    public void For_KeepsTheMapsSpawningForAnAmbientForce()
    {
        var plan = ForcePlan.For(ForceFixtures.Force(ambient: true), Loaded, Score, quota: 0);

        plan.Mode.Should().Be(ForceMode.Ambient);
        plan.ReplacesMapSpawning.Should().BeFalse();
    }

    [Test]
    public void For_FallsBackToTheMapsSpawningWhenAGroupIsntLoaded()
    {
        var plan = ForcePlan.For(ForceFixtures.Force(), ["Haven_Reinforcement_Peacekeeper"], Score, quota: 0);

        plan.Mode.Should().Be(ForceMode.MapSpawning);
        plan.Reason.Should().Contain("Haven_Defense_Constable");
    }

    [Test]
    public void For_TurnsAmbientWhenAnEliminationQuotaIsAboveWhatTheForceCanScore()
    {
        var plan = ForcePlan.For(ForceFixtures.Force(), Loaded, Score, quota: 13);

        plan.Mode.Should().Be(ForceMode.Ambient);
        plan.Reason.Should().Contain("13").And.Contain("12");
    }
}
