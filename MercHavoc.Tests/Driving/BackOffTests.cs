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
}
