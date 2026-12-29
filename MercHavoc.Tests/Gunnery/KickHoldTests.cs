using FluentAssertions;
using MercHavoc.Common.Gunnery;

namespace MercHavoc.Tests.Gunnery;

public class KickHoldTests
{
    private const float TurretSpeed = 40f;

    private KickHold _hold = null!;

    [SetUp]
    public void StartAfresh() => _hold = new KickHold();

    // Force in units of mass and speed, at a lever from the centre of mass, on a body with inertia 15 and an angular damping of 3.
    [TestCase(0f, -1f, 47f, -59.8f, TestName = "ARecoilBehindTheCentre_TurnsTheHullOneWay")]
    [TestCase(0f, 1f, 47f, 59.8f, TestName = "ARecoilAheadOfTheCentre_TurnsItTheOtherWay")]
    [TestCase(1f, 0f, 0f, 0f, TestName = "ARecoilThroughTheCentre_DoesntTurnIt")]
    public void TheHullTurns_AsFarAsEveryShotSpinsItUntilTheDampingStopsIt(float x, float y, float force, float expected) =>
        KickHold.TurnRate(new System.Numerics.Vector2(x, y), new System.Numerics.Vector2(-force, 0f), 1f, 15f, 3f).Should().BeApproximately(expected, 0.1f);

    [TestCase(-60f, 80f, true, TestName = "AKickAwayFromTheTarget_KeepsAGunOff")]
    [TestCase(60f, 80f, false, TestName = "AKickTowardsTheTarget_BringsItRound")]
    [TestCase(-10f, 80f, false, TestName = "AKickTheTurretOutruns_DoesntMatter")]
    [TestCase(60f, -80f, true, TestName = "AKickAwayFromATargetOnTheOtherSide_KeepsAGunOff")]
    public void AKick(float kick, float off, bool keepsOff) => KickHold.KeepsOff(kick, off, TurretSpeed).Should().Be(keepsOff);

    [Test]
    public void AGun_HoldsForThoseThatDealMore()
    {
        _hold.Holds(128f, 41f, 10f).Should().BeTrue();
        _hold.Holds(128f, 41f, 12f).Should().BeTrue();
    }

    [Test]
    public void AGun_DoesntHoldForThoseThatDealLess() => _hold.Holds(20f, 41f, 10f).Should().BeFalse();

    [Test]
    public void AGun_DoesntHoldForLongerThanTheOthersNeedToComeRound()
    {
        _hold.Holds(128f, 41f, 10f);
        _hold.Holds(128f, 41f, 9.9f + KickHold.Longest).Should().BeTrue();

        _hold.Holds(128f, 41f, 10f + KickHold.Longest).Should().BeFalse();
        _hold.Holds(128f, 41f, 11f + KickHold.Longest).Should().BeFalse();
    }

    [Test]
    public void InTheNextFight_AGunHoldsForThemAfresh()
    {
        _hold.Holds(128f, 41f, 10f);

        _hold.Holds(128f, 41f, 60f).Should().BeTrue();
    }

    [Test]
    public void AGunThatLosesItsTargetForAMoment_DoesntHoldAfresh()
    {
        for (var time = 10f; time < 10f + KickHold.Longest; time++)
            _hold.Holds(128f, 41f, time);

        _hold.Holds(128f, 41f, 12f + KickHold.Longest).Should().BeFalse();
    }

    [Test]
    public void OnceTheOthersBear_AGunHoldsForThemAfresh()
    {
        _hold.Holds(128f, 41f, 10f);
        _hold.Holds(0f, 41f, 15f);

        _hold.Holds(128f, 41f, 16f).Should().BeTrue();
    }
}
