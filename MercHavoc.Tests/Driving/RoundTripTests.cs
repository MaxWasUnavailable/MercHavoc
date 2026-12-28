using System;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class RoundTripTests
{
    private static readonly Vector2 Centre = new(10f, 20f);

    private RoundTrip _trip = null!;

    [SetUp]
    public void SetUp() => _trip = new RoundTrip();

    [Test]
    public void Toward_IsTheEndItselfWhenTheStraightWayPassesClearOfTheRoom()
    {
        var to = Centre + new Vector2(10f, 6f);

        _trip.Toward(Centre + new Vector2(-10f, 6f), to, Centre, 5f, _ => true).Should().Be(to);
    }

    [Test]
    public void Toward_TakesTheLongerSideWhenTheShorterIsBlockedAndTheEndItselfWhenBothAre()
    {
        var from = Centre + new Vector2(-10f, 1f);
        var to = Centre + new Vector2(12f, 0f);

        _trip.Toward(from, to, Centre, 5f, point => point.Y < Centre.Y).Y.Should().BeLessThan(Centre.Y);
        _trip.Toward(from, to, Centre, 5f, _ => false).Should().Be(to);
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
            at += Vector2.Normalize(_trip.Toward(at, to, Centre, 5f, _ => true) - at) * 0.2f;
            if (step > 30)
                Vector2.Distance(at, Centre).Should().BeGreaterThan(4.7f);
            if (MathF.Abs(at.X - Centre.X) < 2f)
                MathF.Sign(at.Y - Centre.Y).Should().Be(MathF.Sign(y));
        }

        Vector2.Distance(at, to).Should().BeLessThan(0.5f);
    }

    [Test]
    public void Toward_KeepsTheSideAnObstacleSentItRoundUntilTheTripIsOver()
    {
        var to = Centre + new Vector2(12f, 0f);
        _trip.Toward(Centre + new Vector2(-6f, 1f), to, Centre, 5f, point => point.Y < Centre.Y);

        _trip.Toward(Centre + new Vector2(-6f, 0.5f), to, Centre, 5f, _ => true).Y.Should().BeLessThan(Centre.Y);

        _trip.Forget();
        _trip.Toward(Centre + new Vector2(-6f, 0.5f), to, Centre, 5f, _ => true).Y.Should().BeGreaterThan(Centre.Y);
    }
}
