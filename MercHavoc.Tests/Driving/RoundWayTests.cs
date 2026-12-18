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
}
