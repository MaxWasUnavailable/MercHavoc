using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class ForwardTurnTests
{
    private readonly ForwardTurn _turn = new();

    [TestCase(120, 95)]
    [TestCase(-140, -95)]
    public void Steer_AWayBehindWithTheTailAtAnObstacle_TurnsForwardTowardIt(float way, float steer)
    {
        _turn.Steer(way, noseBlocked: false, tailBlocked: true).Should().Be(steer);
    }

    [Test]
    public void Steer_KeepsTurningForwardOnceTheTailIsClear_UntilTheWayIsAhead()
    {
        _turn.Steer(130f, false, true);

        _turn.Steer(120f, false, false).Should().Be(ForwardTurn.SteerAngle);
        _turn.Steer(100f, false, false).Should().Be(100f);
        _turn.Steer(120f, false, false).Should().Be(120f);
    }

    [Test]
    public void Steer_AWayBehindWithRoomBehind_IsLeftToReverseToward()
    {
        _turn.Steer(130f, false, false).Should().Be(130f);
    }

    [Test]
    public void Steer_AWayFarBehind_TurnsForwardTowardIt()
    {
        _turn.Steer(-130f, false, false, far: true).Should().Be(-ForwardTurn.SteerAngle);
        _turn.Steer(-100f, false, false, far: true).Should().Be(-ForwardTurn.SteerAngle);
        _turn.Steer(-89f, false, false, far: true).Should().Be(-89f);
    }

    [Test]
    public void Steer_AWayFarBehindWithTheNoseAtAnObstacle_ReversesUntilTheTailMeetsOne()
    {
        _turn.Steer(130f, false, false, far: true);

        _turn.Steer(130f, true, false, far: true).Should().Be(130f);
        _turn.Steer(130f, false, false, far: true).Should().Be(130f);
        _turn.Steer(130f, false, true, far: true).Should().Be(ForwardTurn.SteerAngle);
    }

    [Test]
    public void Steer_ANoseAtAnObstacle_EndsTheTurn()
    {
        _turn.Steer(130f, false, true);

        _turn.Steer(130f, true, false).Should().Be(130f);
        _turn.Steer(130f, false, false).Should().Be(130f);
    }

    [Test]
    public void Reset_EndsTheTurn()
    {
        _turn.Steer(130f, false, true);

        _turn.Reset();

        _turn.Steer(130f, false, false).Should().Be(130f);
    }
}
