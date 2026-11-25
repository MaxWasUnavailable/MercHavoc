using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ForceTargetsTests
{
    private static readonly ForceCopy Target = new(0, ForceFixtures.Spawn() with { Target = true }, 0);
    private static readonly ForceCopy Escort = new(1, ForceFixtures.Spawn(), 0);
    private static readonly ForceCopy Marked = new(2, ForceFixtures.Spawn() with { Tag = "target-squad" }, 0);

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

    [Test]
    public void Tally_CountsTheUnitsOfSpawnsWithTheTag_OrTheTargetsWithout()
    {
        var targets = new ForceTargets();
        targets.Fielded(Target, [10, 11]);
        targets.Fielded(Marked, [30]);
        targets.Fielded(Escort, [20]);

        targets.Destroy(30).Should().BeTrue();
        targets.Destroy(10).Should().BeTrue();

        targets.Tally("target-squad").Should().Be(new TargetTally(1, 1));
        targets.Tally(null).Should().Be(new TargetTally(2, 1));
        targets.Tally("other").Should().Be(new TargetTally(0, 0));
        targets.Should().BeEquivalentTo(new { Total = 2, Destroyed = 1 });
    }

    [Test]
    public void StartFielded_MakesATagUnfieldableOnlyWhenNoReinforcementCanFieldIt()
    {
        var withoutReinforcement = new ForceTargets();
        var withReinforcement = new ForceTargets();
        withoutReinforcement.Fielded(Target, [10]);

        withoutReinforcement.StartFielded([Target.Spawn, Marked.Spawn]).Should().BeFalse();
        withReinforcement.StartFielded([Target.Spawn, Marked.Spawn], [Marked.Spawn, Target.Spawn]).Should().BeTrue();

        withoutReinforcement.Tally("target-squad").Unfieldable.Should().BeTrue();
        withoutReinforcement.Tally(null).Unfieldable.Should().BeFalse();
        withReinforcement.Tally("target-squad").Unfieldable.Should().BeFalse();
        withReinforcement.Tally(null).Unfieldable.Should().BeFalse();
        var noTargets = new ForceTargets();
        noTargets.StartFielded([Target.Spawn]);
        noTargets.Tally(null).Unfieldable.Should().BeTrue();
    }

    [Test]
    public void Escape_CountsAnEscapedUnitApartFromTheDestroyed()
    {
        var targets = new ForceTargets();
        targets.Fielded(Marked, [30, 31]);

        targets.Escape(30).Should().BeTrue();
        targets.Destroy(30).Should().BeFalse();

        targets.Tally("target-squad").Should().Be(new TargetTally(2, 0, 1));
    }

    [Test]
    public void Unfieldable_FailsTheTagAndTheTargetsOfTheSpawn_EvenWithUnitsInTheField()
    {
        var targets = new ForceTargets();
        targets.Fielded(Marked, [30]);
        targets.Fielded(Target, [10]);

        targets.Unfieldable(Marked.Spawn with { Target = true });

        targets.Tally("target-squad").Unfieldable.Should().BeTrue();
        targets.Tally(null).Unfieldable.Should().BeTrue();
        targets.GivenUp.Should().BeFalse();
    }

    [TestCase("target-squad")]
    [TestCase(null)]
    public void GiveUp_FailsThatTagOrTheTargetsAlone(string? tag)
    {
        var targets = new ForceTargets();

        targets.GiveUp(tag);

        targets.Tally("target-squad").Unfieldable.Should().Be(tag != null);
        targets.Tally(null).Unfieldable.Should().Be(tag == null);
    }

    [Test]
    public void Mark_CountsAUnitByTheTagOfItsGroupAlone()
    {
        var targets = new ForceTargets();
        targets.Fielded(Escort, [20, 21, 22]);
        targets.Mark("marked", 21);

        targets.Destroy(20).Should().BeFalse();
        targets.Destroy(21).Should().BeTrue();

        targets.Tally("marked").Should().Be(new TargetTally(1, 1));
        targets.Tally("plain").Should().Be(new TargetTally(0, 0));
    }

    [Test]
    public void GroupTags_AreUnfieldableAndMissedAsTheSpawnsTagIs()
    {
        var column = ForceFixtures.Spawn() with { GroupTags = ["marked", null] };
        var unrouted = new ForceTargets();
        var unspawned = new ForceTargets();
        var missed = new ForceTargets();

        unrouted.Unfieldable(column);
        unspawned.StartFielded([column]);
        missed.Missed(column, ["marked", null]);
        missed.StartFielded([column]);

        unrouted.Tally("marked").Unfieldable.Should().BeTrue();
        unspawned.Tally("marked").Unfieldable.Should().BeTrue();
        missed.Tally("marked").Should().Be(new TargetTally(1, 0, Missed: 1));
    }

    [Test]
    public void Missed_UnitsThatFailedToSpawnCountButCanNeverBeDestroyed()
    {
        var targets = new ForceTargets();
        targets.Fielded(Target, [10]);
        targets.Missed(Target.Spawn, [null]);
        targets.Missed(Marked.Spawn with { Target = true }, [null, null]);

        targets.Destroy(10).Should().BeTrue();

        targets.Total.Should().Be(4);
        targets.Eliminated.Should().BeFalse();
        targets.Tally("target-squad").Should().Be(new TargetTally(2, 0, Missed: 2));
        targets.Tally(null).Should().Be(new TargetTally(4, 1, Missed: 3));
        targets.StartFielded([Marked.Spawn with { Target = true }]).Should().BeFalse();
        targets.GivenUp.Should().BeFalse();
    }
}
