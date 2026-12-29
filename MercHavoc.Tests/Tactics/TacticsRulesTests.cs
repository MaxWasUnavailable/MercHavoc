using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Tactics;
using NUnit.Framework;

namespace MercHavoc.Tests.Tactics;

[TestFixture]
public class TacticsRulesTests
{
    private const float Range = 30f;

    private static readonly Vector2 Opponent = new(0f, 100f);
    private static readonly Vector2 Given = new(0f, 70f);
    private static readonly Vector2 South = new(0f, -1f);
    private static readonly Vector2 East = new(1f, 0f);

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

    [Test]
    public void AttackAngle_OnATargetThatFacesTheSquad_GoesRoundItsSide()
    {
        var place = new AttackAngle().Next(On(South), _ => true)!.Value;

        Vector2.Distance(place, Opponent).Should().BeApproximately(Range, 0.01f);
        Vector2.Dot(Vector2.Normalize(place - Opponent), South).Should().BeLessThan(0.6f);
    }

    [Test]
    public void AttackAngle_OnATargetThatFacesAway_StaysWhereTheSquadHasIt() =>
        Vector2.Distance(new AttackAngle().Next(On(-South), _ => true)!.Value, Given).Should().BeLessThan(0.01f);

    [Test]
    public void AttackAngle_WithAnotherOpponentOnThatSide_GoesTheOtherWay() =>
        new AttackAngle().Next(On(South, new Vector2(30f, 100f), new Vector2(35f, 85f)), _ => true)!.Value.X.Should().BeLessThan(0f);

    [Test]
    public void AttackAngle_WithAnotherOpponentBehindThePlace_PrefersOneWithAnOpponentBesideIt()
    {
        var behind = new Vector2(0f, 45f);

        var place = new AttackAngle().Next(On(Vector2.Zero, behind, new Vector2(25f, 95f), new Vector2(-25f, 95f)), _ => true)!.Value;

        Vector2.Distance(place, Given).Should().BeGreaterThan(10f);
    }

    [Test]
    public void AttackAngle_WhenItsPlaceNoLongerServes_TakesAnother()
    {
        var angle = new AttackAngle();
        var place = angle.Next(On(South), _ => true)!.Value;

        angle.Next(On(South), point => Vector2.Distance(point, place) > 1f).Should().NotBeNull().And.NotBe(place);
    }

    [Test]
    public void AttackAngle_WhenTheTargetTurnsALittle_KeepsToItsPlace()
    {
        var angle = new AttackAngle();
        var place = angle.Next(On(South), _ => true);

        angle.Next(On(Vector2.Normalize(South + East * 0.2f)), _ => true).Should().Be(place);
        angle.Next(On(Vector2.Normalize(South - East * 0.2f)), _ => true).Should().Be(place);
    }

    [Test]
    public void AttackAngle_WithoutAPlaceThatServes_IsNone() => new AttackAngle().Next(On(South), _ => false).Should().BeNull();

    private static Attack On(Vector2 facing, params Vector2[] others) => new(Given, Given, Opponent, facing, Range, others);
}
