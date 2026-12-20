using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Items;

namespace MercHavoc.Tests.Items;

public class WeaponAutoloaderTests
{
    [Test]
    public void Problem_NoneForAMagazineOfSeveralShots() => WeaponAutoloader.Problem(30, 1, false).Should().BeNull();

    [TestCase(1, 1, false, "a shot empties its magazine")]
    [TestCase(4, 4, false, "a shot empties its magazine")]
    [TestCase(12, 6, false, "it takes a round per projectile of a salvo of 6")]
    [TestCase(8, 1, true, "it already recharges")]
    public void Problem_RefusesAWeaponItCantApplyTo(int rounds, int roundsPerShot, bool recharges, string problem) =>
        WeaponAutoloader.Problem(rounds, roundsPerShot, recharges).Should().Be(problem);

    [Test]
    public void Keywords_GiveTheDelay_AndRowsTheRateWhereItHasOne()
    {
        WeaponAutoloader.Plain.Keywords.Single().Values.Should().Equal(new Dictionary<string, string> { ["delay"] = "0.5 s" });
        WeaponAutoloader.Plain.Rows.Should().BeEmpty();
        new WeaponAutoloader(0, 3).Rows.Should().Equal(new StatRow("Recharge rate", "3/s"));
    }

    [Test]
    public void TopUpTime_SpacesTheMagazineAtTheRate() => WeaponAutoloader.TopUpTime(75, 3, 1.5, 1.5).Should().Be(25);

    [Test]
    public void TopUpTime_ScalesAsTheSpawnedReloadTimeDoes()
    {
        // A module's recharge divides the reload time the weapon spawns with, and so speeds its top-up alike; its delay of 0 stays 0.
        var spawned = new ModuleAbilities(1, 1.35, 0.5).Recharging(new WeaponRecharge(true, 1.5, 0));

        spawned.Delay.Should().Be(0);
        (75 / WeaponAutoloader.TopUpTime(75, 3, spawned.ReloadTime, 1.5)).Should().BeApproximately(3 * 1.35, 0.01);
    }
}
