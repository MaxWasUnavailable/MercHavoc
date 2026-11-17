using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ForcePlanTests
{
    private static readonly IReadOnlyCollection<string> Loaded = ["Haven_Defense_Constable", "Haven_Reinforcement_Peacekeeper"];

    [Test]
    public void GroupNames_ListsEachGroupOnce()
    {
        var force = ForceFixtures.Force() with
        {
            Reinforcements = [new ForceReinforcement(new ForceSpawn("heavy", ["Haven_Reinforcement_Peacekeeper", "Haven_Defense_Constable"], 1,
                ForcePlacement.Sectors, ForceOrder.Hunt, null, false, ForceEntry.Ground, null, 1), new ForceTrigger(ForceTriggerKind.AfterSeconds, 60), 1, 0, null)]
        };

        force.GroupNames.Should().Equal("Haven_Defense_Constable", "Haven_Reinforcement_Peacekeeper");
    }

    [Test]
    public void For_FieldsAFiniteForceInsteadOfTheMapsSpawning()
    {
        var plan = ForcePlan.For(ForceFixtures.Force(), Loaded);

        plan.Mode.Should().Be(ForceMode.Fielded);
        plan.ReplacesMapSpawning.Should().BeTrue();
        plan.Reason.Should().BeNull();
    }

    [Test]
    public void For_KeepsTheMapsSpawningForAnAmbientForce()
    {
        var plan = ForcePlan.For(ForceFixtures.Force(ambient: true), Loaded);

        plan.Mode.Should().Be(ForceMode.Ambient);
        plan.ReplacesMapSpawning.Should().BeFalse();
    }

    [Test]
    public void For_FallsBackToTheMapsSpawningWhenAGroupIsntLoaded()
    {
        var plan = ForcePlan.For(ForceFixtures.Force(), ["Haven_Reinforcement_Peacekeeper"]);

        plan.Mode.Should().Be(ForceMode.MapSpawning);
        plan.Reason.Should().Contain("Haven_Defense_Constable");
    }
}
