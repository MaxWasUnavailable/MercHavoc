using FluentAssertions;
using MercHavoc.Common.Weapons;

namespace MercHavoc.Tests.Weapons;

public class WeaponMathTests
{
    [TestCase(100f, 0f, 2f, 0f, 200f, TestName = "Distance_OfASteadyProjectile")]
    [TestCase(250f, 150f, 0.25f, 0f, 57.8125f, TestName = "Distance_OfASlowingProjectile")]
    [TestCase(80f, 160f, 1f, 0f, 20f, TestName = "Distance_OfAProjectileThatComesToAStandstill")]
    [TestCase(15f, -300f, 1f, 0f, 165f, TestName = "Distance_OfAProjectileThatSpeedsUp")]
    [TestCase(100f, 100f, 1f, 0.5f, 87.5f, TestName = "Distance_OfAProjectileThatSlowsAfterCoasting")]
    [TestCase(100f, 100f, 0.5f, 1f, 50f, TestName = "Distance_OfAProjectileGoneBeforeItSlows")]
    public void Distance_IsHowFarTheProjectileFliesInItsLife(float speed, float deceleration, float seconds, float coast, float distance) =>
        ProjectileFlight.Distance(speed, deceleration, seconds, coast).Should().BeApproximately(distance, 0.001f);

    [TestCase(100f, 0f, 2f, 0f, 50f, 0.5f, TestName = "Seconds_OfASteadyProjectile")]
    [TestCase(250f, 150f, 1f, 0f, 57.8125f, 0.25f, TestName = "Seconds_OfASlowingProjectile")]
    [TestCase(100f, 100f, 2f, 0.5f, 87.5f, 1f, TestName = "Seconds_OfAProjectileThatSlowsAfterCoasting")]
    [TestCase(100f, 0f, 2f, 0f, 900f, 2f, TestName = "Seconds_ToWhereAProjectileDoesNotReachIsItsLife")]
    public void Seconds_IsHowLongTheProjectileTakesThere(float speed, float deceleration, float life, float coast, float distance, float seconds) =>
        ProjectileFlight.Seconds(speed, deceleration, life, distance, coast).Should().BeApproximately(seconds, 0.001f);

    [TestCase(1, 1, 0.25f, 4f, 0.25f, TestName = "ShotsPerSecond_OfASingleShotWeaponFollowsTheReload")]
    [TestCase(3, 1, 0.5f, 1f, 1.5f, TestName = "ShotsPerSecond_AveragesTheMagazineAndTheReload")]
    [TestCase(8, 8, 1f, 0.5f, 1f, TestName = "ShotsPerSecond_CountsASalvoThatEmptiesTheMagazineAsOneShot")]
    [TestCase(10, 4, 1f, 4f, 0.5f, TestName = "ShotsPerSecond_CountsTheLastPartOfAMagazineAsAShot")]
    public void ShotsPerSecond_IsTheSustainedRate(int rounds, int perShot, float interval, float reload, float rate) =>
        MagazineCycle.ShotsPerSecond(rounds, perShot, interval, reload).Should().BeApproximately(rate, 0.001f);

    [TestCase(20, 0.5f, 5f, 2f, TestName = "ShotsPerSecond_OfAMagazineThatLasts")]
    [TestCase(2, 0.5f, 10f, 0.5f, TestName = "ShotsPerSecond_OfAMagazineThatRunsOut")]
    [TestCase(3, 0.5f, 1f, 1.5f, TestName = "ShotsPerSecond_OfAMagazineReloadedInTime")]
    public void ShotsPerSecond_WithinAFewSeconds(int rounds, float interval, float reload, float rate) =>
        MagazineCycle.ShotsPerSecond(rounds, 1, interval, reload, within: 4f).Should().BeApproximately(rate, 0.001f);
}
