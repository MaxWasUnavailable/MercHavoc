using FluentAssertions;
using MercHavoc.Common.Gunnery;

namespace MercHavoc.Tests.Gunnery;

public class TurretGunTests
{
    [Test]
    public void Pick_TakesTheStrongestWeaponOnTheTurretItself() =>
        TurretGun.Pick([new TurretGun(true, 10f), new TurretGun(true, 30f), new TurretGun(false, 90f)]).Should().Be(1);

    [Test]
    public void Pick_WithoutOneOfItsOwn_TakesTheStrongestOfTheTurretsOnIt() =>
        TurretGun.Pick([new TurretGun(false, 10f), new TurretGun(false, 30f)]).Should().Be(1);

    [Test]
    public void Pick_WithoutAWeapon_IsNone() => TurretGun.Pick([]).Should().BeNull();
}
