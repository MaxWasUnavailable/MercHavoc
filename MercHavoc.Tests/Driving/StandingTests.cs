using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class StandingTests
{
    [Test]
    public void Settled_OnlyOnceTheVehicleHasStoodForTheSettleTime()
    {
        var standing = new Standing();
        standing.Settled(0f, 3f).Should().BeFalse();

        standing.Settled(1f, 0.2f).Should().BeFalse();
        standing.Settled(Standing.Settle - 0.1f, 0.2f).Should().BeFalse();
        standing.Settled(Standing.Settle, 0.2f).Should().BeTrue();
    }

    [Test]
    public void Settled_StartsAfreshWhenACreepingVehicleMovesAgain()
    {
        var standing = new Standing();
        standing.Settled(0f, 0f).Should().BeFalse();
        standing.Settled(Standing.Settle, 0f).Should().BeTrue();

        standing.Settled(5f, GiveWay.Moving).Should().BeFalse();
        standing.Settled(6f, 0.5f).Should().BeFalse();
        standing.Settled(7f, 0.5f).Should().BeTrue();
    }
}
