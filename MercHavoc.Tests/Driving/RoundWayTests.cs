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
    public void Toward_IsTheEndItselfWhenTheStraightWayPassesClearOfTheRoom()
    {
        var to = Centre + new Vector2(10f, 6f);

        RoundWay.Toward(Centre + new Vector2(-10f, 6f), to, Centre, 5f).Should().Be(to);
    }

    [TestCase(-10f, 1f)]
    [TestCase(-5f, 1f)]
    [TestCase(-3f, 1f)]
    [TestCase(-10f, -1f)]
    public void Toward_LeadsRoundTheRoomOnTheShorterSide(float x, float y)
    {
        var from = Centre + new Vector2(x, y);
        var to = Centre + new Vector2(12f, 0f);
        var at = from;
        for (var step = 0; step < 200 && Vector2.Distance(at, to) > 0.2f; step++)
        {
            at += Vector2.Normalize(RoundWay.Toward(at, to, Centre, 5f) - at) * 0.2f;
            if (step > 30)
                Vector2.Distance(at, Centre).Should().BeGreaterThan(4.7f);
            if (MathF.Abs(at.X - Centre.X) < 2f)
                MathF.Sign(at.Y - Centre.Y).Should().Be(MathF.Sign(y));
        }

        Vector2.Distance(at, to).Should().BeLessThan(0.5f);
    }
}
