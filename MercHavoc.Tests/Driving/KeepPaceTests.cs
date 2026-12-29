using System;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class KeepPaceTests
{
    private const float Walk = 7f;
    private static readonly Vector2 Walking = new(Walk, 0f);

    [Test]
    public void Speed_AtThePlaceIsTheLeaders() => SpeedFrom(Vector2.Zero).Should().BeApproximately(Walk, 0.001f);

    [Test]
    public void Speed_BehindThePlaceCatchesUpWithinTheHorizon() => SpeedFrom(new Vector2(-6f, 0f)).Should().BeApproximately(Walk + 4f, 0.001f);

    [Test]
    public void Speed_AheadOfThePlaceIsSlower() => SpeedFrom(new Vector2(6f, 0f)).Should().BeApproximately(Walk - 4f, 0.001f);

    [Test]
    public void Ahead_WaitsForAPlaceThatIsOnItsWay()
    {
        var at = new Vector2(20f, 2f);

        KeepPace.Ahead(at, Vector2.Zero, Walking).Should().Be(at);
    }

    [Test]
    public void Ahead_DrivesAcrossToAPlaceOnTheOtherSideWithoutTurningBack()
    {
        KeepPace.Ahead(new Vector2(20f, 15f), Vector2.Zero, Walking).Should().Be(new Vector2(20f, 0f));
    }

    [Test]
    public void Ahead_IsThePlaceOfAStandingLeader()
    {
        KeepPace.Ahead(new Vector2(20f, 0f), Vector2.Zero, new Vector2(0.5f, 0f)).Should().Be(Vector2.Zero);
    }

    // A vehicle's speed follows its engine's by its drag.
    [TestCase(25f, 1f)]
    [TestCase(25f, 3f)]
    [TestCase(12f, 2f)]
    public void AFasterVehicleKeepsAnEvenPaceBehindAWalkingLeader(float top, float drag)
    {
        const float step = 0.02f;
        float at = -6f, speed = 0f, slowest = float.MaxValue, fastest = 0f;
        for (var time = 0f; time < 20f; time += step)
        {
            var ahead = KeepPace.Ahead(new Vector2(at, 0f), new Vector2(Walk * time, 0f), Walking).X - at;
            speed += (MathF.Min(KeepPace.Speed(ahead), top) - speed) * drag * step;
            at += speed * step;
            if (time < 6f)
                continue;
            slowest = MathF.Min(slowest, speed);
            fastest = MathF.Max(fastest, speed);
        }

        slowest.Should().BeGreaterThan(Walk - 0.5f);
        fastest.Should().BeLessThan(Walk + 0.5f);
        at.Should().BeApproximately(Walk * 20f, 1f);
    }

    // Its engine stops within 3 of the place, and it rolls on by its drag.
    [TestCase(39f, 1.5f)]
    [TestCase(26f, 3.5f)]
    [TestCase(6f, 4.5f)]
    public void AVehicleAtFullSpeedComesToRestAtAStandingPlace(float top, float drag)
    {
        const float step = 0.02f, arrived = 3f;
        float left = 100f, speed = top;
        for (var time = 0f; time < 30f; time += step)
        {
            var engine = left < arrived ? 0f : MathF.Min(KeepPace.Speed(left), top);
            speed += (engine - speed) * drag * step;
            left -= speed * step;
        }

        MathF.Abs(left).Should().BeLessThan(arrived + 1f);
    }

    private static float SpeedFrom(Vector2 at) => KeepPace.Speed(Vector2.Distance(at, KeepPace.Ahead(at, Vector2.Zero, Walking)));
}
