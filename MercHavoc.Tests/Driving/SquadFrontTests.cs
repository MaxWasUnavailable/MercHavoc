using System;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadFrontTests
{
    private static readonly Vector2 North = new(0f, 1f);
    private static readonly Vector2 East = new(1f, 0f);

    private SquadFront _front = null!;
    private float _time;

    [SetUp]
    public void SetUp()
    {
        _front = new SquadFront();
        _time = 0f;
        _front.Face(_time, North, null);
    }

    [Test]
    public void Face_TurnsToTheLeadersHeadingNoFasterThanTheRate()
    {
        Pass(1f, East, null);
        Off(North).Should().BeApproximately(SquadFront.Rate, 1f);

        Pass(1.2f, East, null);
        Off(East).Should().BeLessThan(2f);
    }

    [Test]
    public void Face_LeavesASlightTurnAlone()
    {
        Pass(3f, Turned(15f), null);

        _front.Facing.Should().Be(North);
    }

    [Test]
    public void Face_TurnsAboutAtOnce()
    {
        Pass(0.02f, -North, null);

        Off(-North).Should().BeLessThan(0.1f);
    }

    [Test]
    public void Face_KeepsToAnOpponentWhereverTheLeaderHeadsAndForAWhileAfterItIsLost()
    {
        Pass(3f, North, East * 40f);
        Off(East).Should().BeLessThan(2f);

        Pass(SquadFront.Memory - 0.5f, North, null);
        Off(East).Should().BeLessThan(2f);

        Pass(3f, North, null);
        Off(North).Should().BeLessThan(2f);
    }

    private void Pass(float seconds, Vector2 heading, Vector2? threat)
    {
        for (var end = _time + seconds; _time < end; _time += 0.02f)
            _front.Face(_time, heading, threat);
    }

    private float Off(Vector2 way) => MathF.Acos(Math.Clamp(Vector2.Dot(_front.Facing, way), -1f, 1f)) * 180f / MathF.PI;

    private static Vector2 Turned(float degrees) => Vector2.Transform(North, Matrix3x2.CreateRotation(degrees * MathF.PI / 180f));
}
