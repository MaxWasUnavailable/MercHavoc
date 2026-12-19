using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ScreenBoxTests
{
    private const double Gap = 6;

    // The notices' stack under the contract tab, centred on a 1920 wide screen.
    private static readonly ScreenBox Stack = new(760, 64, 400, 80);

    [Test]
    public void Below_NothingInTheWay_KeepsTheBox()
    {
        ScreenBox health = new(0, 0, 420, 100);

        Stack.Below([health], Gap).Should().Be(Stack);
    }

    [Test]
    public void Below_ABoxInTheWay_MovesTheBoxBelowIt()
    {
        ScreenBox banner = new(700, 50, 520, 40);

        Stack.Below([banner], Gap).Should().Be(Stack with { Y = 96 });
    }

    [Test]
    public void Overlaps_BoxesThatOnlyTouch_DoNot()
    {
        ScreenBox box = new(100, 100, 50, 50);

        box.Overlaps(new ScreenBox(150, 100, 50, 50)).Should().BeFalse();
        box.Overlaps(new ScreenBox(100, 150, 50, 50)).Should().BeFalse();
        box.Overlaps(new ScreenBox(149, 149, 50, 50)).Should().BeTrue();
    }

    [Test]
    public void Below_ABoxInTheWayOnceMoved_MovesTheBoxBelowThatToo()
    {
        ScreenBox lower = new(900, 150, 100, 30), banner = new(700, 50, 520, 40);

        Stack.Below([lower, banner], Gap).Should().Be(Stack with { Y = 186 });
    }
}
