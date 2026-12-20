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
}
