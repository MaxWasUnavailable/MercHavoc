using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class HullTurnTests
{
    private const float Cone = 12f;

    private HullTurn _turn = null!;

    [SetUp]
    public void SetUp() => _turn = new HullTurn();

    private static NarrowMount Mount(float off, float halfWidth = 5f, float damage = 50f) => new(off, halfWidth, damage);

    [TestCase(90f, HullTurn.SteerAngle)]
    [TestCase(-170f, -HullTurn.SteerAngle)]
    public void Steer_ATargetOutsideTheTraverse_TurnsTowardIt(float off, float steer)
    {
        _turn.Steer(true, [Mount(off)], Cone).Should().Be(steer);
    }

    [Test]
    public void Steer_ATargetTheMountCanFireOn_StaysStill()
    {
        _turn.Steer(true, [Mount(10f)], Cone).Should().BeNull();
    }

    [Test]
    public void Steer_KeepsTurningUntilTheTargetIsWithinTheTraverse()
    {
        _turn.Steer(true, [Mount(40f)], Cone);

        _turn.Steer(true, [Mount(8f)], Cone).Should().Be(HullTurn.SteerAngle);
        _turn.Steer(true, [Mount(5f)], Cone).Should().BeNull();
        _turn.Steer(true, [Mount(8f)], Cone).Should().BeNull();
    }

    [Test]
    public void Steer_AFixedMount_StopsOncePastTheTarget()
    {
        _turn.Steer(true, [Mount(40f, 0f)], Cone);

        _turn.Steer(true, [Mount(1f, 0f)], Cone).Should().Be(HullTurn.SteerAngle);
        _turn.Steer(true, [Mount(-2f, 0f)], Cone).Should().BeNull();
    }

    [Test]
    public void Steer_TurnsForTheMountDealingTheMostDamage()
    {
        _turn.Steer(true, [Mount(60f, damage: 30f), Mount(-60f, damage: 80f)], Cone).Should().Be(-HullTurn.SteerAngle);
    }

    [Test]
    public void Steer_AVehicleNotStanding_DoesNotTurnAndEndsItsTurn()
    {
        _turn.Steer(true, [Mount(40f)], Cone);

        _turn.Steer(false, [Mount(40f)], Cone).Should().BeNull();
        _turn.Steer(true, [Mount(10f)], Cone).Should().BeNull();
    }

    [Test]
    public void Steer_NoMountReachingTheTarget_DoesNotTurn()
    {
        _turn.Steer(true, [], Cone).Should().BeNull();
    }
}
