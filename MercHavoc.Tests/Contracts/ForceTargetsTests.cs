using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ForceTargetsTests
{
    private static readonly ForceCopy Target = new(0, ForceFixtures.Spawn() with { Target = true }, 0);
    private static readonly ForceCopy Escort = new(1, ForceFixtures.Spawn(), 0);

    [Test]
    public void Fielded_CountsOnlyTheUnitsOfTargetCopies()
    {
        var targets = new ForceTargets();

        targets.Fielded(Target, [10, 11]);
        targets.Fielded(Escort, [20]);

        targets.Total.Should().Be(2);
        targets.Destroyed.Should().Be(0);
        targets.Eliminated.Should().BeFalse();
    }

    [Test]
    public void Destroy_CountsEachTargetUnitOnceAndIgnoresOthers()
    {
        var targets = new ForceTargets();
        targets.Fielded(Target, [10, 11]);
        targets.Fielded(Escort, [20]);

        targets.Destroy(10).Should().BeTrue();
        targets.Destroy(10).Should().BeFalse();
        targets.Destroy(20).Should().BeFalse();

        targets.Destroyed.Should().Be(1);
        targets.Eliminated.Should().BeFalse();
    }

    [Test]
    public void Eliminated_OnceEveryTargetInTheFieldIsDestroyed()
    {
        var targets = new ForceTargets();
        targets.Fielded(Target, [10, 11]);

        targets.Destroy(10);
        targets.Destroy(11);

        targets.Eliminated.Should().BeTrue();
    }

    [Test]
    public void Eliminated_NotBeforeAnyTargetIsFielded()
    {
        new ForceTargets().Eliminated.Should().BeFalse();
    }

    [Test]
    public void StartFielded_GivesUpWhenTheStartHasTargetsButNoneWasFielded()
    {
        var targets = new ForceTargets();

        targets.StartFielded([Target.Spawn]).Should().BeTrue();

        targets.GivenUp.Should().BeTrue();
        targets.Fielded(Target with { Id = 2 }, [30]);
        targets.GivenUp.Should().BeTrue();
    }

    [Test]
    public void StartFielded_KeepsCountingWithTargetsFieldedOrOnlyInReinforcements()
    {
        var fielded = new ForceTargets();
        fielded.Fielded(Target, [10]);
        var reinforcementsOnly = new ForceTargets();

        fielded.StartFielded([Target.Spawn]).Should().BeFalse();
        reinforcementsOnly.StartFielded([Escort.Spawn]).Should().BeFalse();

        fielded.GivenUp.Should().BeFalse();
        reinforcementsOnly.GivenUp.Should().BeFalse();
    }

    [Test]
    public void Fielded_ATargetArrivingLaterAddsToTheTotal()
    {
        var targets = new ForceTargets();
        targets.Fielded(Target, [10]);
        targets.Destroy(10);

        targets.Fielded(Target with { Id = 2 }, [30]);

        targets.Total.Should().Be(2);
        targets.Eliminated.Should().BeFalse();
    }
}
