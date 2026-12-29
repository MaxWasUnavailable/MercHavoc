using FluentAssertions;
using MercHavoc.Common.Piloting;

namespace MercHavoc.Tests.Piloting;

public class GoodSideTests
{
    [TestCase(0.4, 1.0, 1)]
    [TestCase(1.0, 0.4, -1)]
    [TestCase(1.0, 0.9, 0)]
    [TestCase(0.1, 0.75, 0)]
    [TestCase(0.0, 1.0, 0)]
    public void Turn_PutsTheBetterArmInFrontUnlessItIsWornOrTheOtherIsGone(double left, double right, int turn) =>
        new GoodSide().Turn(left, right).Should().Be(turn);

    [Test]
    public void Turn_ChangesOverOnceTheOtherArmIsClearlyBetter()
    {
        var side = new GoodSide();
        side.Turn(0.83, 1.0).Should().Be(1);

        side.Turn(0.83, 0.81).Should().Be(1);
        side.Turn(0.83, 0.6).Should().Be(-1);
    }

    [Test]
    public void Turn_FacesTheOpponentOnceTheArmInFrontIsWorn()
    {
        var side = new GoodSide();
        side.Turn(0.4, 1.0).Should().Be(1);

        side.Turn(0.4, 0.79).Should().Be(0);
    }
}
