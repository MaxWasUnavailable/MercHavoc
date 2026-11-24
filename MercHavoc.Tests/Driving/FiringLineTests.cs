using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class FiringLineTests
{
    private const float Spacing = 6f;
    private const float Step = 0.2f;

    private static readonly Vector2 Target = new(100f, 0f);

    private FiringLine _line = null!;

    [SetUp]
    public void SetUp() => _line = new FiringLine();

    [Test]
    public void Aside_IsNullWithoutAnotherWithinTheSpacing() =>
        Aside(Vector2.Zero, [new Vector2(0f, 6f), new Vector2(-7f, 0f)]).Should().BeNull();

    [TestCase(2f)]
    [TestCase(-2f)]
    public void Aside_StartsAwayFromTheOthersAcrossTheLineToTheTarget(float otherY) =>
        Aside(Vector2.Zero, [new Vector2(0f, otherY)]).Should().Be(new Vector2(0f, otherY > 0f ? -Spacing : Spacing));

    [TestCase(true)]
    [TestCase(false)]
    public void Aside_StartsOnTheGivenSideWhenTheOthersAreOnNone(bool left) =>
        Aside(Vector2.Zero, [Vector2.Zero], left).Should().Be(new Vector2(0f, left ? Spacing : -Spacing));

    [Test]
    public void Aside_KeepsItsSideUntilTheVehicleStandsClear()
    {
        Aside(Vector2.Zero, [new Vector2(0f, -2f)])!.Value.Y.Should().BePositive();
        Aside(Vector2.Zero, [new Vector2(0f, 2f)])!.Value.Y.Should().BePositive();
        Aside(Vector2.Zero, []).Should().BeNull();
        Aside(Vector2.Zero, [new Vector2(0f, 2f)])!.Value.Y.Should().BeNegative();
    }

    [Test]
    public void Aside_ChangesSideOnceWhenItsWayIsBlockedAndStandsWhenBothAre()
    {
        Aside(Vector2.Zero, [Vector2.Zero], true, point => point.Y > 0f ? null : point)!.Value.Y.Should().BeNegative();
        Aside(Vector2.Zero, [Vector2.Zero], true, point => point.Y < 0f ? null : point).Should().BeNull();
        Aside(Vector2.Zero, [Vector2.Zero])!.Value.Y.Should().BeNegative();
        Aside(Vector2.Zero, [Vector2.Zero], true, _ => null).Should().BeNull();

        Aside(Vector2.Zero, []).Should().BeNull();
        Aside(Vector2.Zero, [Vector2.Zero], true, point => point.Y > 0f ? null : point)!.Value.Y.Should().BeNegative("it stood clear, so it may change side again");
    }

    [TestCase(15f, 6)]
    [TestCase(27f, 5)]
    [TestCase(54f, 8)]
    public void Aside_LinesVehiclesUpAtTheirDistanceApartFromEachOther(float distance, int count)
    {
        var lines = Enumerable.Range(0, count).Select(_ => new FiringLine()).ToList();
        var places = Enumerable.Range(0, count).Select(i => Target - new Vector2(distance - 0.1f, 0.01f * i)).ToList();

        var moving = true;
        for (var tick = 0; moving && tick < 2000; tick++)
        {
            moving = false;
            for (var i = 0; i < count; i++)
            {
                var goal = Vector2.Distance(places[i], Target) >= distance
                    ? Target
                    : lines[i].Aside(places[i], Target, places.Take(i), Spacing, i % 2 == 0, point => point);
                if (goal == null)
                    continue;
                moving = true;
                places[i] += Vector2.Normalize(goal.Value - places[i]) * Step;
            }
        }

        moving.Should().BeFalse();
        places.Should().OnlyContain(place => Vector2.Distance(place, Target) > distance - 0.5f && Vector2.Distance(place, Target) < distance);
        for (var i = 0; i < count; i++)
            places.Take(i).Should().OnlyContain(other => Vector2.Distance(other, places[i]) >= Spacing);
    }

    private Vector2? Aside(Vector2 position, IEnumerable<Vector2> others, bool left = true, Func<Vector2, Vector2?>? place = null) =>
        _line.Aside(position, Target, others, Spacing, left, place ?? (point => point));
}
