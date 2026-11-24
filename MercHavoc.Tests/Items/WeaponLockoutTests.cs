using FluentAssertions;
using MercHavoc.Core.Items;

namespace MercHavoc.Tests.Items;

public class WeaponLockoutTests
{
    private const double Jam = 0;
    private const double NoJam = 0.99;

    private static readonly WeaponFaults Jams = new(new WeaponJam(2, 3), null);
    private static readonly WeaponFaults Overheats = new(null, new WeaponHeat(25, 50));

    [TestCase(100, "after 1 shot")]
    [TestCase(40, "after 3 shots")]
    [TestCase(33.3333333, "after 3 shots")]
    [TestCase(2, "after 50 shots")]
    [TestCase(0.16, "after 625 shots")]
    [TestCase(0.01, "after 10000 shots")]
    public void Heat_OverheatsAfterTheShotsItsRowShows(double perShot, string shown)
    {
        var faults = new WeaponFaults(null, new WeaponHeat(perShot, 25));
        var lockout = new WeaponLockout(faults);

        for (var shot = 1; shot < faults.Heat!.ShotsToLimit; shot++)
            lockout.Fire(NoJam, false);

        lockout.IsLocked.Should().BeFalse();
        lockout.Fire(NoJam, false);
        lockout.IsLocked.Should().BeTrue();
        faults.Rows.Should().Equal(("Overheats", shown));
    }

    [Test]
    public void Faults_ShowARowEach()
    {
        new WeaponFaults(new WeaponJam(2.5, 1.5), new WeaponHeat(2, 25)).Rows.Should().Equal(("Jams", "2.5%"), ("Overheats", "after 50 shots"));
        WeaponFaults.None.Rows.Should().BeEmpty();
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
        lockout.Pass(1.5, false);
        lockout.IsLocked.Should().BeTrue();
        lockout.Shown.Should().Be(0.5);
        lockout.Pass(1.5, false);
        lockout.IsLocked.Should().BeFalse();
        (lockout.Rounds, lockout.Jams).Should().Be((2, 1));
    }

    [Test]
    public void ARoundFiredDuringAJam_DoesntJamAgain()
    {
        var lockout = new WeaponLockout(Jams);
        lockout.Fire(Jam, false);
        lockout.Pass(1.5, false);

        lockout.Fire(Jam, false);

        lockout.Jams.Should().Be(1);
        lockout.Shown.Should().Be(0.5);
        lockout.Pass(1.5, false);
        lockout.IsLocked.Should().BeFalse();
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
