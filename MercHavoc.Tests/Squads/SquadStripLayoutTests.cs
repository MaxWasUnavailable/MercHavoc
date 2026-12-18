using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Squads;

namespace MercHavoc.Tests.Squads;

public class SquadStripLayoutTests
{
    private const double ScreenHeight = 1080;

    [Test]
    public void Of_StacksThePlayerTheSquadHeaderTheSquadmatesAndTheOrders_DockedToTheBottomLeft()
    {
        var strip = SquadStripLayout.Of(ScreenHeight, 3, 3);

        var stack = new List<StripBox> { strip.Player!.Card, strip.Header! }
            .Concat(strip.Squadmates.Select(s => s.Card))
            .Append(strip.Orders[0])
            .ToList();
        for (var i = 1; i < stack.Count; i++)
            stack[i].Y.Should().BeGreaterThanOrEqualTo(stack[i - 1].Bottom, $"box {i} is below box {i - 1}");
        strip.Bounds.X.Should().Be(SquadStripLayout.Margin);
        strip.Bounds.Bottom.Should().Be(ScreenHeight - SquadStripLayout.Margin);
        strip.Bounds.Y.Should().Be(strip.Player.Card.Y);
        strip.Bounds.Bottom.Should().Be(strip.Orders[0].Bottom);
    }

    [Test]
    public void Of_GivesThePlayerTheLargerPicture_WithTheTextBesideIt()
    {
        var strip = SquadStripLayout.Of(ScreenHeight, 3, 2);

        var player = strip.Player!;
        player.Picture.Width.Should().BeGreaterThan(strip.Squadmates[0].Picture.Width);
        player.Text.X.Should().BeGreaterThan(player.Picture.Right);
        player.Text.Right.Should().Be(strip.Bounds.Right);
    }

    [Test]
    public void Of_GrowsThePlayerCardWithItsLinesAndTitle_AndCentresThePicture()
    {
        var few = SquadStripLayout.Of(ScreenHeight, 2, 0).Player!;
        var many = SquadStripLayout.Of(ScreenHeight, 7, 0).Player!;

        few.Card.Height.Should().Be(SquadStripLayout.PlayerPicture);
        many.Card.Height.Should().Be((7 + 1) * SquadStripLayout.LineHeight);
        (many.Picture.Y - many.Card.Y).Should().BeApproximately(many.Card.Bottom - many.Picture.Bottom, 1e-9);
    }

    [Test]
    public void Of_SplitsTheOrdersAcrossTheStripAndPutsAllAtTheHeaderEnd()
    {
        var strip = SquadStripLayout.Of(ScreenHeight, 3, 1);

        strip.Orders.Should().HaveCount(3);
        strip.Orders[0].X.Should().Be(strip.Bounds.X);
        strip.Orders[2].Right.Should().BeApproximately(strip.Bounds.Right, 1e-9);
        strip.Orders[1].X.Should().BeGreaterThan(strip.Orders[0].Right);
        strip.All!.Right.Should().Be(strip.Header!.Right);
        strip.All.Y.Should().Be(strip.Header.Y);
    }

    [Test]
    public void Of_LeavesOutTheSquadPartWithoutSquadmates()
    {
        var strip = SquadStripLayout.Of(ScreenHeight, 3, 0);

        strip.Header.Should().BeNull();
        strip.All.Should().BeNull();
        strip.Squadmates.Should().BeEmpty();
        strip.Orders.Should().BeEmpty();
        strip.Bounds.Should().Be(strip.Player!.Card);
    }

    [Test]
    public void Of_PutsTheEscortRowBetweenTheSquadmatesAndTheOrders_TwoLinesHighForAnyCount()
    {
        var few = SquadStripLayout.Of(ScreenHeight, 3, 2, 1);
        var many = SquadStripLayout.Of(ScreenHeight, 3, 2, 8);

        var escort = many.Escort!;
        escort.Y.Should().BeGreaterThanOrEqualTo(many.Squadmates[1].Card.Bottom);
        many.Orders[0].Y.Should().BeGreaterThanOrEqualTo(escort.Bottom);
        escort.Height.Should().Be(SquadStripLayout.EscortLines * SquadStripLayout.LineHeight);
        few.Escort!.Height.Should().Be(escort.Height);
    }

    [Test]
    public void Of_PutsAPipPerEscortedUnitAtTheEndOfTheEscortsFirstLine_InOrder()
    {
        var strip = SquadStripLayout.Of(ScreenHeight, 3, 1, 3);

        var pips = strip.EscortPips;
        pips.Should().HaveCount(3);
        pips[2].Right.Should().BeApproximately(strip.Escort!.Right, 1e-9);
        pips[1].Right.Should().BeLessThan(pips[2].X);
        pips[0].Right.Should().BeLessThan(pips[1].X);
        pips.Should().OnlyContain(p => p.Y >= strip.Escort.Y && p.Bottom <= strip.Escort.Y + SquadStripLayout.LineHeight);
    }

    [Test]
    public void Of_GivesTheEscortTheOrdersWithoutSquadmates()
    {
        var strip = SquadStripLayout.Of(ScreenHeight, 3, 0, 1);

        strip.Header.Should().BeNull();
        strip.All.Should().BeNull();
        strip.Escort.Should().NotBeNull();
        strip.Orders.Should().HaveCount(3);
        strip.Bounds.Bottom.Should().Be(strip.Orders[0].Bottom);
    }

    [Test]
    public void Of_FitsTheLargestSquadAndEscortInTheLowerTwoThirds()
    {
        var strip = SquadStripLayout.Of(ScreenHeight, 7, 3, 8);

        strip.Bounds.Y.Should().BeGreaterThan(ScreenHeight / 3);
    }

    [Test]
    public void Of_LeavesOutThePlayerCardWithoutPlayerLines()
    {
        var strip = SquadStripLayout.Of(ScreenHeight, null, 2);

        strip.Player.Should().BeNull();
        strip.Bounds.Y.Should().Be(strip.Header!.Y);
    }
}
