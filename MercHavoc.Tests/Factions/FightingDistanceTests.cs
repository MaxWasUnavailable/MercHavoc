using FluentAssertions;
using MercHavoc.Core.Factions;

namespace MercHavoc.Tests.Factions;

public class FightingDistanceTests
{
    private static readonly WeaponReach Laser = new(150, 32);
    private static readonly WeaponReach Cutter = new(32, 117);

    [Test]
    public void Of_IsTheWantedDistanceWhileTheWeaponsReachFurther() =>
        FightingDistance.Of(54, [Laser, Laser, new WeaponReach(double.PositiveInfinity, 20)]).Should().Be(54);

    [Test]
    public void Of_ClosesInForTheWeaponsThatDealMostOfTheDamage() =>
        FightingDistance.Of(54, [Cutter, Laser, Laser, Laser]).Should().Be(32 * FightingDistance.ReachFraction);

    [Test]
    public void Of_LeavesAShortWeaponOutOfReachWhileTheOthersDealHalfOfTheDamage() =>
        FightingDistance.Of(54, [Cutter, Laser, Laser, Laser, Laser]).Should().Be(54);

    [Test]
    public void Of_KeepsTheWantedDistanceWhenItIsShorterThanTheReach() =>
        FightingDistance.Of(15, [Cutter, Laser]).Should().Be(15);

    [Test]
    public void Of_IgnoresWeaponsThatDealNoDamage()
    {
        FightingDistance.Of(54, [new WeaponReach(5, 0), Laser]).Should().Be(54);
        FightingDistance.Of(54, [new WeaponReach(5, 0)]).Should().Be(54);
        FightingDistance.Of(54, []).Should().Be(54);
    }
}
