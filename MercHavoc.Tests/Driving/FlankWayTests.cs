using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class FlankWayTests
{
    private const float Room = 5f;
    private const float Berth = 30f;

    // The player at the origin fires along x at an opponent 80 ahead.
    private static readonly FireLane Lane = new(Vector2.Zero, new Vector2(84f, 0f), 4f, 10f);
    private static readonly Vector2 Left = new(80f, 36f);

    [Test]
    public void Next_IsTheSpot_WhenTheWayPassesTheLane() => Next(new Vector2(-6f, 12f), Left).Should().Be(Left);

    [Test]
    public void Next_IsTheSpot_FromWithinTheLane() => Next(new Vector2(40f, -3f), Left).Should().Be(Left);

    [Test]
    public void Next_LeadsRoundBehindThePlayer_FromItsOtherSide()
    {
        var at = new Vector2(20f, -14f);

        var first = Next(at, Left);
        first.X.Should().BeNegative();
        first.Y.Should().BeNegative();
        var second = Next(first, Left);
        second.X.Should().BeNegative();
        second.Y.Should().BePositive();
        Next(second, Left).Should().Be(Left);
    }

    [Test]
    public void Next_LeadsRoundBeyondTheOpponent_FromFarAhead() => Next(new Vector2(90f, -40f), Left).X.Should().BeGreaterThan(84f);

    [Test]
    public void Crosses_IsTrueOnlyForAWayThroughTheLane()
    {
        Lane.Crosses(new Vector2(40f, -30f), new Vector2(40f, 30f)).Should().BeTrue();
        Lane.Crosses(new Vector2(-1f, -30f), new Vector2(-1f, 30f)).Should().BeFalse();
        Lane.Crosses(new Vector2(85f, -30f), new Vector2(85f, 30f)).Should().BeFalse();
        Lane.Crosses(new Vector2(40f, 12f), new Vector2(40f, 30f)).Should().BeFalse();
        Lane.Crosses(new Vector2(40f, 0f), new Vector2(41f, 0f)).Should().BeTrue();
    }

    private static Vector2 Next(Vector2 at, Vector2 spot) => FlankWay.Next(at, spot, Lane, Room, Berth);
}
