using System;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class RoundWayTests
{
    private static readonly Vector2 Centre = new(10f, 20f);

    [Test]
    public void Length_IsTheStraightWayWhenItPassesClearOfTheRoom()
    {
        RoundWay.Length(Centre + new Vector2(-10f, 6f), Centre + new Vector2(10f, 6f), Centre, 5f).Should().BeApproximately(20f, 0.001f);
    }

    [Test]
    public void Length_GoesRoundTheRoomWhenTheStraightWayPassesWithinIt()
    {
        var expected = 2f * MathF.Sqrt(75f) + 5f * MathF.PI / 3f;

        RoundWay.Length(Centre + new Vector2(-10f, 0f), Centre + new Vector2(10f, 0f), Centre, 5f).Should().BeApproximately(expected, 0.001f);
    }

    [Test]
    public void Length_IsTheStraightWayFromWithinTheRoom()
    {
        RoundWay.Length(Centre + new Vector2(-2f, 0f), Centre + new Vector2(10f, 0f), Centre, 5f).Should().BeApproximately(12f, 0.001f);
    }

    [Test]
    public void Via_IsTheEndWhenTheStraightWayPassesClear()
    {
        var to = Centre + new Vector2(10f, 6f);

        RoundWay.Via(Centre + new Vector2(-10f, 6f), to, Centre, 5f).Should().Be(to);
    }

    [TestCase(1f)]
    [TestCase(-1f)]
    public void Via_IsThePointOfTheRoomsEdgeTheWayTouchesOnTheShorterSide(float side)
    {
        var from = Centre + new Vector2(-10f, side);
        var to = Centre + new Vector2(10f, 2f * side);

        var via = RoundWay.Via(from, to, Centre, 5f);

        Vector2.Distance(via, Centre).Should().BeApproximately(5f, 0.001f);
        RoundWay.Passing(Centre, from, via).Should().BeApproximately(5f, 0.01f);
        MathF.Sign(via.Y - Centre.Y).Should().Be((int)side);
    }
}
