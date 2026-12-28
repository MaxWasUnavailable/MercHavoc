using System;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;

namespace MercHavoc.Tests.Squads;

public class OrderWheelLayoutTests
{
    private const double Width = 1920;
    private const double Height = 1080;
    private const double Footer = 30;

    [TestCase(20, SquadOrder.Engage)]
    [TestCase(77, SquadOrder.Flank)]
    [TestCase(130, SquadOrder.FocusFire)]
    [TestCase(180, SquadOrder.Hold)]
    [TestCase(230, SquadOrder.Guard)]
    [TestCase(280, SquadOrder.Follow)]
    [TestCase(340, SquadOrder.TakePosition)]
    public void At_GivesTheOrderInThatDirection_HoweverFarOut(double degrees, SquadOrder order)
    {
        At(degrees, OrderWheelLayout.RingRadius + 5).Should().Be(WheelItem.Of(order));
        At(degrees, OrderWheelLayout.Radius * 3).Should().Be(WheelItem.Of(order));
    }

    [TestCase(60, SquadStance.Aggressive)]
    [TestCase(180, SquadStance.Defensive)]
    [TestCase(300, SquadStance.Evasive)]
    public void At_GivesTheStanceOfTheInnerRing(double degrees, SquadStance stance)
    {
        At(degrees, OrderWheelLayout.HubRadius + 5).Should().Be(WheelItem.Of(stance));
        At(degrees, OrderWheelLayout.RingRadius - 5).Should().Be(WheelItem.Of(stance));
    }

    [Test]
    public void At_GivesNothingInTheHub() => At(90, OrderWheelLayout.HubRadius - 1).Should().BeNull();

    [Test]
    public void Slices_AreUnderTheirOwnLabels()
    {
        OrderWheelLayout.Slices.Should().HaveCount(10).And.OnlyContain(slice => OrderWheelLayout.At(slice.LabelX, slice.LabelY) == slice.Item);
    }

    [Test]
    public void Place_CentresTheWheelOnASpotWithRoomRoundIt() => Place(900, 500).Should().Be((900, 500));

    [Test]
    public void Place_KeepsTheWheelAndItsTextOnTheScreen()
    {
        var (left, top) = Place(0, 0);
        var (right, bottom) = Place(Width, Height);

        left.Should().BeGreaterThanOrEqualTo(OrderWheelLayout.Radius);
        top.Should().BeGreaterThanOrEqualTo(OrderWheelLayout.Radius);
        right.Should().BeLessThanOrEqualTo(Width - OrderWheelLayout.Radius);
        bottom.Should().BeLessThanOrEqualTo(Height - OrderWheelLayout.Radius - Footer);
    }

    [Test]
    public void Place_MovesTheWheelTheShortestWayOffThePanels()
    {
        var tab = new ScreenBox(840, 0, 240, 40);

        var (x, y) = Place(960, 180, tab);

        x.Should().Be(960);
        (y - OrderWheelLayout.Radius).Should().BeGreaterThanOrEqualTo(tab.Bottom);
        y.Should().BeLessThan(tab.Bottom + OrderWheelLayout.Radius + 20);
    }

    [Test]
    public void Place_OnlyKeepsToTheScreen_WhenNoPlaceIsClear() => Place(900, 500, new ScreenBox(0, 0, Width, Height)).Should().Be((900, 500));

    [Test]
    public void Pointer_PicksNothingUntilItHasMoved()
    {
        var pointer = new WheelPointer(500, 500, 500, 400);

        pointer.At(500, 400).Should().BeNull();
        pointer.At(503, 400).Should().BeNull();
        pointer.At(520, 380).Should().Be(WheelItem.Of(SquadOrder.Engage));
        pointer.At(501, 400).Should().Be(WheelItem.Of(SquadOrder.Engage));
        pointer.At(500, 500).Should().BeNull();
    }

    [Test]
    public void Pointer_PicksFurtherOutOnlyOnceItHasBeenOnTheWheel()
    {
        var pointer = new WheelPointer(500, 500, 900, 100);

        pointer.At(880, 120).Should().BeNull();
        pointer.At(500, 380).Should().Be(WheelItem.Of(SquadOrder.Engage));
        pointer.At(520, 100).Should().Be(WheelItem.Of(SquadOrder.Engage));
    }

    private static (double X, double Y) Place(double x, double y, params ScreenBox[] keepOut) =>
        OrderWheelLayout.Place(x, y, Footer, Width, Height, keepOut);

    private static WheelItem? At(double degrees, double distance) =>
        OrderWheelLayout.At(distance * Math.Sin(degrees * Math.PI / 180), -distance * Math.Cos(degrees * Math.PI / 180));
}
