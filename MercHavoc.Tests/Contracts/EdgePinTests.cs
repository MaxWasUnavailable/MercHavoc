using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class EdgePinTests
{
    private const double Width = 1920;
    private const double Height = 1080;
    private const double Inset = 40;

    // A mark 20 wide and high with its label 22 below it, the label 80 wide.
    private static readonly ScreenBox Footprint = new(-40, -10, 80, 32);

    [Test]
    public void Of_APointOnScreen_IsNotPinned()
    {
        EdgePin.Of(Width, Height, Inset, 1900, 20).Should().BeNull();
    }

    [Test]
    public void Of_APointOnTheScreensEdge_IsNotPinned()
    {
        EdgePin.Of(Width, Height, Inset, Width, Height).Should().BeNull();
        EdgePin.Of(Width, Height, Inset, 0, 0).Should().BeNull();
    }

    [Test]
    public void Of_APointOffScreen_IsPinnedInsideTheEdgeItLiesBeyond()
    {
        EdgePin.Of(Width, Height, Inset, 3000, 540).Should().Be(new EdgePin(Width - Inset, 540, ScreenSide.Right));
        EdgePin.Of(Width, Height, Inset, -500, 540).Should().Be(new EdgePin(Inset, 540, ScreenSide.Left));
        EdgePin.Of(Width, Height, Inset, 960, 2000).Should().Be(new EdgePin(960, Height - Inset, ScreenSide.Bottom));
    }

    [Test]
    public void Of_APointBeyondACorner_IsPinnedOnTheLineFromTheScreensCentre()
    {
        var pin = EdgePin.Of(Width, Height, Inset, 3840, -1080)!.Value;

        pin.Side.Should().Be(ScreenSide.Top);
        pin.Y.Should().Be(Inset);
        // On the line from the centre (960, 540) towards (3840, -1080).
        ((pin.X - 960) / (pin.Y - 540)).Should().BeApproximately((3840 - 960) / (-1080 - 540.0), 1e-9);
    }

    [Test]
    public void ClearOf_NoPanelInTheWay_KeepsThePin()
    {
        var pin = new EdgePin(Width - Inset, 540, ScreenSide.Right);

        pin.ClearOf([new ScreenBox(1700, 0, 220, 260)], Footprint, Width, Height, Inset).Should().Be(pin);
    }

    [Test]
    public void ClearOf_ACornerPanel_SlidesThePinAlongItsEdgePastThePanel()
    {
        var radar = new ScreenBox(1700, 0, 220, 260);

        // Along the right edge, down below the radar: the footprint's top (10 above the mark) clears its bottom.
        new EdgePin(Width - Inset, 100, ScreenSide.Right).ClearOf([radar], Footprint, Width, Height, Inset)
            .Should().Be(new EdgePin(Width - Inset, 270, ScreenSide.Right));
        // Along the top edge, left of the radar: the footprint's right (40 right of the mark) clears its left.
        new EdgePin(1800, Inset, ScreenSide.Top).ClearOf([radar], Footprint, Width, Height, Inset)
            .Should().Be(new EdgePin(1660, Inset, ScreenSide.Top));
    }

    [Test]
    public void ClearOf_PanelsStackedAlongTheEdge_SlidesPastAllOfThem()
    {
        ScreenBox health = new(0, 0, 420, 100), objectives = new(0, 100, 380, 150);

        new EdgePin(Inset, 80, ScreenSide.Left).ClearOf([health, objectives], Footprint, Width, Height, Inset)
            .Should().Be(new EdgePin(Inset, 260, ScreenSide.Left));
    }

    [Test]
    public void ClearOf_APanelMidEdge_SlidesThePinToItsNearerSide()
    {
        var comms = new ScreenBox(1700, 400, 220, 200);

        // Its top (400) is nearer the pin at 450 than its bottom (600): the footprint's bottom (22 below the mark) meets it.
        new EdgePin(Width - Inset, 450, ScreenSide.Right).ClearOf([comms], Footprint, Width, Height, Inset)
            .Should().Be(new EdgePin(Width - Inset, 378, ScreenSide.Right));
        // Its bottom is nearer the pin at 560: the footprint's top (10 above the mark) meets it.
        new EdgePin(Width - Inset, 560, ScreenSide.Right).ClearOf([comms], Footprint, Width, Height, Inset)
            .Should().Be(new EdgePin(Width - Inset, 610, ScreenSide.Right));
    }

    [Test]
    public void ClearOf_PanelsCoveringTheWholeEdge_KeepsThePin()
    {
        var pin = new EdgePin(Inset, 540, ScreenSide.Left);

        pin.ClearOf([new ScreenBox(0, 0, 400, 600), new ScreenBox(0, 580, 400, 500)], Footprint, Width, Height, Inset).Should().Be(pin);
    }

    [Test]
    public void Inside_ABoxPastTheScreensEdge_IsMovedOntoTheScreen()
    {
        new ScreenBox(-8, 500, 80, 22).Inside(Width, Height).Should().Be(new ScreenBox(0, 500, 80, 22));
        new ScreenBox(1848, 1070, 80, 22).Inside(Width, Height).Should().Be(new ScreenBox(1840, 1058, 80, 22));
        new ScreenBox(500, 500, 80, 22).Inside(Width, Height).Should().Be(new ScreenBox(500, 500, 80, 22));
    }

    [Test]
    public void Union_OfTwoBoxes_SpansBoth()
    {
        new ScreenBox(10, 20, 30, 40).Union(new ScreenBox(0, 50, 20, 30)).Should().Be(new ScreenBox(0, 20, 40, 60));
    }
}
