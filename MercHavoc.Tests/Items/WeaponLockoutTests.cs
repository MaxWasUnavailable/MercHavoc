using FluentAssertions;
using MercHavoc.Core.Items;
using MercHavoc.Core.Traits;

namespace MercHavoc.Tests.Items;

public class WeaponLockoutTests
{
    private const double Jam = 0;
    private const double NoJam = 0.99;

    private static readonly WeaponFaults Jams = new(0.02, 0, 0);
    private static readonly WeaponFaults Overheats = new(0, 4, 2);

    private static Trait Weapon(string id, params TraitEffect[] effects) => new(id, id, "", effects, TraitTarget.Weapon);

    private static TraitEffect Overheat(int shots, double coolSeconds) => new(TraitEffectKind.Overheat, shots, CoolSeconds: coolSeconds);

    [Test]
    public void Faults_AddUpJamsAndTakeTheWorstOverheat()
    {
        WeaponFaults.Of([
            Weapon("a", new TraitEffect(TraitEffectKind.Jam, 2), Overheat(40, 3)),
            Weapon("b", new TraitEffect(TraitEffectKind.Jam, 1), Overheat(30, 2)),
            Weapon("c", new TraitEffect(TraitEffectKind.FireRate, 50))
        ]).Should().Be(new WeaponFaults(0.03, 30, 3));
        WeaponFaults.Of([Weapon("a", new TraitEffect(TraitEffectKind.Jam, 60)), Weapon("b", new TraitEffect(TraitEffectKind.Jam, 60))]).JamChance.Should().Be(1);
        WeaponFaults.Of([]).Should().Be(new WeaponFaults(0, 0, 0));
    }

    [Test]
    public void AJam_LocksForTheClearTime()
    {
        var lockout = new WeaponLockout(Jams);

        lockout.Fire(0.02, false);
        lockout.IsLocked.Should().BeFalse();
        lockout.Fire(0.019, false);
        lockout.IsLocked.Should().BeTrue();
        lockout.Shown.Should().Be(1);
        lockout.Pass(WeaponLockout.ClearSeconds / 2, false);
        lockout.IsLocked.Should().BeTrue();
        lockout.Shown.Should().Be(0.5);
        lockout.Pass(WeaponLockout.ClearSeconds / 2, false);
        lockout.IsLocked.Should().BeFalse();
        (lockout.Rounds, lockout.Jams).Should().Be((2, 1));
    }

    [Test]
    public void ARoundThatStartsAReload_LocksNothing_AndEndsALockout()
    {
        var jammed = new WeaponLockout(Jams);
        jammed.Fire(Jam, true);
        jammed.IsLocked.Should().BeFalse();
        jammed.Fire(Jam, false);
        jammed.Fire(NoJam, true);
        jammed.IsLocked.Should().BeFalse();

        var hot = new WeaponLockout(Overheats);
        for (var round = 0; round < 4; round++)
            hot.Fire(NoJam, round == 3);
        hot.IsLocked.Should().BeFalse();
        hot.Shown.Should().Be(1);
    }

    [Test]
    public void Overheating_LocksAtTheLimitUntilCold()
    {
        var lockout = new WeaponLockout(Overheats);

        for (var round = 0; round < 3; round++)
        {
            lockout.Fire(Jam, false);
            lockout.Pass(1, true);
        }

        lockout.IsLocked.Should().BeFalse();
        lockout.Shown.Should().Be(0.75);
        lockout.Fire(Jam, false);
        lockout.IsLocked.Should().BeTrue();
        lockout.Pass(1.5, false);
        lockout.IsLocked.Should().BeTrue();
        lockout.Shown.Should().Be(0.25);
        lockout.Pass(0.5, false);
        lockout.IsLocked.Should().BeFalse();
        lockout.Shown.Should().Be(0);
        (lockout.Overheats, lockout.Jams).Should().Be((1, 0));
    }

    [Test]
    public void FiringInBursts_LetsTheHeatFall()
    {
        var lockout = new WeaponLockout(Overheats);

        for (var burst = 0; burst < 10; burst++)
        {
            lockout.Fire(NoJam, false);
            lockout.Fire(NoJam, false);
            lockout.Pass(WeaponLockout.CoolDelay, false);
            lockout.Shown.Should().Be(0.5);
            lockout.Pass(1, false);
            lockout.Shown.Should().Be(0);
        }

        lockout.Overheats.Should().Be(0);
    }

    [Test]
    public void TheRoundsOfASalvoStillFiring_KeepAnOverheatedWeaponLocked()
    {
        var lockout = new WeaponLockout(Overheats);
        for (var round = 0; round < 6; round++)
            lockout.Fire(NoJam, false);

        lockout.Shown.Should().Be(1);
        lockout.Overheats.Should().Be(1);
        lockout.Pass(1.9, false);
        lockout.IsLocked.Should().BeTrue();
    }
}
