using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class PlaceReachedTests
{
    [TestCase(2.9f, false, true)]
    [TestCase(3.1f, false, false)]
    [TestCase(4.9f, true, true)]
    [TestCase(5.1f, true, false)]
    public void AVehicleStopsNearItsPlaceAndStaysUntilItIsFurtherOff(float off, bool stands, bool reached)
    {
        PlaceReached.Holds(off, way: 0f, stands, pivots: true).Should().Be(reached);
    }

    [TestCase(4f, 100f, false, true)]
    [TestCase(4f, -100f, false, true)]
    [TestCase(4f, 60f, false, false)]
    [TestCase(6f, 100f, false, false)]
    [TestCase(4f, 100f, true, false)]
    public void AVehicleThatTurnsOnlyWhileMovingStopsRatherThanCircleRoundItsPlace(float off, float way, bool pivots, bool reached)
    {
        PlaceReached.Holds(off, way, stands: false, pivots).Should().Be(reached);
    }
}
