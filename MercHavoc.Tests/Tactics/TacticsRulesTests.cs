using FluentAssertions;
using MercHavoc.Common.Tactics;
using NUnit.Framework;

namespace MercHavoc.Tests.Tactics;

[TestFixture]
public class TacticsRulesTests
{
    [TestCase(40f, 25f)]
    [TestCase(30f, 18f)]
    [TestCase(40f, 40f)]
    public void Keeps_WithAnotherOpponentNearer_StaysOnTheTarget(float target, float nearest) =>
        TargetKept.Keeps(target, nearest).Should().BeTrue();

    [TestCase(40f, 12f)]
    [TestCase(60f, 19f)]
    public void Keeps_WithAnotherOpponentWalkedUp_TurnsToIt(float target, float nearest) =>
        TargetKept.Keeps(target, nearest).Should().BeFalse();

    [TestCase(36f, true)]
    [TestCase(40f, false)]
    public void IsAsNear_ToTheNearestOpponent_WithinAQuarterFurther(float distance, bool near) =>
        TargetKept.IsAsNear(distance, 30f).Should().Be(near);

    [Test]
    public void BestRange_OfAWeaponWithoutFalloff_IsWhereAMovingTargetStaysInReach() =>
        BestRange.Of([new WeaponRange(10f, 40f)], 48f).Should().Be(34f);

    [Test]
    public void BestRange_OfAWeaponThatStrays_IsNearer() =>
        BestRange.Of([new WeaponRange(10f, 100f, Spread: 8f)], 48f).Should().BeLessThan(20f);

    [Test]
    public void BestRange_OfAWeaponThatFallsOff_IsWhereThatStarts() =>
        BestRange.Of([new WeaponRange(10f, 100f, 0f, 30f, 20f, 0.8f)], 48f).Should().BeInRange(30f, 32f);

    [Test]
    public void BestRange_OfAShortAndALongWeapon_FollowsTheOneThatDealsMore()
    {
        BestRange.Of([new WeaponRange(50f, 24f), new WeaponRange(10f, 100f)], 48f).Should().Be(20f);
        BestRange.Of([new WeaponRange(1f, 24f), new WeaponRange(50f, 100f)], 48f).Should().Be(48f);
    }

    [Test]
    public void BestRange_WithoutAWeapon_IsNone() => BestRange.Of([], 48f).Should().BeNull();

}
