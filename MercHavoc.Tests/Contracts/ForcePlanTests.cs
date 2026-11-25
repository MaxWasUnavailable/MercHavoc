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

    [Test]
    public void For_FieldsTheForceWithoutAnImportedUnitThatIsntLoaded()
    {
        var force = ForceFixtures.Force() with
        {
            Reinforcements = [new ForceReinforcement(ForceFixtures.Spawn() with { Groups = [ForceUnit.OfImport("scavenger-2arms")] },
                new ForceTrigger(ForceTriggerKind.AfterSeconds, 60), 1, 0, null)]
        };

        force.Imports.Should().Equal("scavenger-2arms");
        force.GroupNames.Should().Equal("Haven_Defense_Constable");
        ForcePlan.For(force, Loaded).Mode.Should().Be(ForceMode.Fielded);
    }

    [Test]
    public void For_FieldsVariantUnitsWhileTheirVariantsAreAvailable()
    {
        var force = ForceFixtures.Force() with { Start = [ForceFixtures.Spawn() with { Groups = [ForceUnit.OfVariant("badger-g2"), "Haven_Defense_Constable"] }] };

        force.GroupNames.Should().Equal("Haven_Defense_Constable");
        force.Variants.Should().Equal("badger-g2");
        ForcePlan.For(force, Loaded, ["badger-g2"]).Mode.Should().Be(ForceMode.Fielded);
    }

    [Test]
    public void For_NeverHandsAForceOfVariantsToTheMapsSpawning()
    {
        var force = ForceFixtures.Force() with { Start = [ForceFixtures.Spawn() with { Groups = [ForceUnit.OfVariant("badger-g2")] }] };

        var missingVariant = ForcePlan.For(force, Loaded, []);
        var missingGroup = ForcePlan.For(force with { Start = [force.Start[0] with { Groups = [ForceUnit.OfVariant("badger-g2"), "Haven_Defense_Warden"] }] },
            Loaded, ["badger-g2"]);

        missingVariant.Should().BeEquivalentTo(new { Mode = ForceMode.Unfielded, ReplacesMapSpawning = true, FieldsForce = false });
        missingVariant.Reason.Should().Contain("badger-g2");
        missingGroup.Mode.Should().Be(ForceMode.Unfielded);
        missingGroup.Reason.Should().Contain("Haven_Defense_Warden");
        ForcePlan.For(ForceFixtures.Force(), []).Should().BeEquivalentTo(new { Mode = ForceMode.MapSpawning, ReplacesMapSpawning = false, FieldsForce = false });
    }
}
