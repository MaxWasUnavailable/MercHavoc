using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class PlacelessTests
{
    [Test]
    public void AVehicleWithoutAPlaceForAWhile_GivesUp()
    {
        var placeless = new Placeless();

        placeless.GivesUp(1, 10f, false).Should().BeFalse();
        placeless.GivesUp(1, 10f + Placeless.Patience, false).Should().BeTrue();
        placeless.GivesUp(2, 10f + Placeless.Patience, false).Should().BeFalse("it only just lost its place");
    }

    [Test]
    public void AVehicleThatHasAPlaceAgain_StartsAfresh()
    {
        var placeless = new Placeless();
        placeless.GivesUp(1, 10f, false);
        placeless.GivesUp(1, 11f, true).Should().BeFalse();

        placeless.GivesUp(1, 10f + Placeless.Patience, false).Should().BeFalse();
    }
}
