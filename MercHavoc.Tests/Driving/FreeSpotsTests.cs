using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class FreeSpotsTests
{
    private static readonly Vector2 Centre = new(100f, 100f);

    [Test]
    public void Near_TakesTheFirstSpotThatIsClearAndPlaceable()
    {
        var spot = FreeSpots.Near(Centre, _ => true, _ => true);

        Vector2.Distance(spot, Centre).Should().BeApproximately(8f, 0.01f);
    }

    [Test]
    public void Near_SkipsSpotsThatAreNotPlaceable()
    {
        var spot = FreeSpots.Near(Centre, _ => true, s => s.X <= Centre.X);

        spot.X.Should().BeLessThanOrEqualTo(Centre.X);
    }

    [Test]
    public void Near_TakesTheFirstClearSpotWhenNoneIsPlaceable()
    {
        var first = FreeSpots.Near(Centre, _ => true, _ => true);

        FreeSpots.Near(Centre, _ => true, _ => false).Should().Be(first);
    }

    [Test]
    public void Near_StandsBesideTheCentreWhenNothingIsClear()
    {
        FreeSpots.Near(Centre, _ => false, _ => true).Should().Be(new Vector2(110f, 100f));
    }
}
