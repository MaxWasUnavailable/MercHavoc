using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class EdgePinTests
{
    private const double Width = 1920;
    private const double Height = 1080;
    private const double Inset = 40;

    [Test]
    public void Of_APointOnScreen_IsNotPinned()
    {
        EdgePin.Of(Width, Height, Inset, 1900, 20).Should().BeNull();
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
}
