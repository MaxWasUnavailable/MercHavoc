using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class GraphFitTests
{
    // The clearances of a mission scene's small, medium and large grids.
    private static readonly float?[] Grids = [0.35f, 2.5f, 3.5f];

    [Test]
    public void Pick_TakesTheSmallestClearanceThatFitsTheVehicle()
    {
        GraphFit.Pick(Grids, 1.8f).Should().Be(1);
        GraphFit.Pick(Grids, 0.3f).Should().Be(0);
        GraphFit.Pick(Grids, 3f).Should().Be(2);
    }

    [Test]
    public void Pick_TakesTheLargestClearanceWhenNoneFits()
    {
        GraphFit.Pick(Grids, 5f).Should().Be(2);
    }

    [Test]
    public void Pick_SkipsGraphsWithoutAKnownClearance()
    {
        GraphFit.Pick([null, 2.5f], 1f).Should().Be(1);
        GraphFit.Pick([null, null], 1f).Should().BeNull();
    }
}
