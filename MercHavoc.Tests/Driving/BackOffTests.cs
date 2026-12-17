using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class BackOffTests
{
    [TestCase(0, 1, false)]
    [TestCase(90, 2, false)]
    [TestCase(110, 1, false)]
    [TestCase(110, 2, true)]
    [TestCase(110, 3, false)]
    [TestCase(150, 1, true)]
    [TestCase(150, 2, true)]
    public void Forward_IsTheWayBackForAVehicleThatReversed(float angle, int strike, bool forward)
    {
        BackOff.Forward(angle, strike).Should().Be(forward);
    }

    [TestCase(120, 60)]
    [TestCase(-120, -60)]
    public void Wheeled_WithItsTailAtAnObstacle_DrivesForwardTurningTowardTheWay(float way, float angle)
    {
        BackOff.Wheeled(way, 1, noseBlocked: false, tailBlocked: true).Should().Be(angle);
    }

    [TestCase(120, -120)]
    [TestCase(-30, 120)]
    public void Wheeled_WithItsNoseAtAnObstacle_ReversesWithItsTailSwungAwayFromTheWay(float way, float angle)
    {
        BackOff.Wheeled(way, 1, noseBlocked: true, tailBlocked: false).Should().Be(angle);
    }

    [TestCase(110, 1, false, false, 180)]
    [TestCase(110, 2, false, false, 0)]
    [TestCase(-30, 1, true, true, 180)]
    public void Wheeled_WithBothEndsFreeOrBlocked_BacksOffAlongTheWayItFaces(float way, int strike, bool nose, bool tail, float angle)
    {
        BackOff.Wheeled(way, strike, nose, tail).Should().Be(angle);
    }
}
