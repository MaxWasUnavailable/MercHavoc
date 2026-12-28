using System;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadLeadTests
{
    private static readonly Vector2 North = new(0f, 1f);
    private static readonly Vector2 East = new(1f, 0f);

    private SquadLead _lead = null!;

    [SetUp]
    public void SetUp() => _lead = new SquadLead(Vector2.Zero, North);

    [Test]
    public void Heading_IsTheInitialOneUntilTheLeaderMovesFour()
    {
        _lead.Observe(new Vector2(3.9f, 0f), 1f);
        _lead.Heading.Should().Be(North);
        _lead.Moves.Should().Be(0);

        _lead.Observe(new Vector2(4f, 0f), 2f);
        _lead.Heading.Should().Be(East);
        _lead.Moves.Should().Be(1);
    }

    [Test]
    public void Heading_IsTheLastMove()
    {
        _lead.Observe(new Vector2(4f, 0f), 1f);
        _lead.Observe(new Vector2(4f, 4f), 2f);

        _lead.Heading.Should().Be(North);
        _lead.Moves.Should().Be(2);
    }

    [Test]
    public void IsStill_OnceTheLeaderStoodForTwoSeconds()
    {
        _lead.IsStill(0f).Should().BeTrue();

        _lead.Observe(new Vector2(4f, 0f), 1f);

        _lead.IsStill(2.9f).Should().BeFalse();
        _lead.IsStill(3f).Should().BeTrue();
    }

    [Test]
    public void IsStill_OnceTheLeaderStopsAfterAMove()
    {
        _lead.Observe(new Vector2(5f, 0f), 1f);
        for (var second = 2; second <= 4; second++)
            _lead.Observe(new Vector2(5f, 0f), second);

        _lead.IsStill(3f).Should().BeTrue();
    }

    [Test]
    public void IsStill_WhileTheLeaderOnlyShuffles()
    {
        for (var second = 1; second <= 10; second++)
            _lead.Observe(new Vector2(second % 2 * 0.9f, 0f), second);

        _lead.IsStill(10f).Should().BeTrue();
    }

    [Test]
    public void IsStill_NotWhileTheLeaderCreeps()
    {
        // One unit a second, from a second in, when it has first drifted a unit.
        for (var step = 4; step <= 40; step++)
        {
            _lead.Observe(new Vector2(0f, step * 0.25f), step * 0.25f);
            _lead.IsStill(step * 0.25f).Should().BeFalse();
        }
    }

    [Test]
    public void Velocity_FollowsTheLeadersWithinAboutASecond()
    {
        for (var step = 0; step <= 50; step++)
            _lead.Observe(new Vector2(step * 0.14f, 0f), step * 0.02f);
        _lead.Velocity.X.Should().BeInRange(6f, 7f);

        for (var step = 51; step <= 100; step++)
            _lead.Observe(new Vector2(7f, 0f), step * 0.02f);
        _lead.Velocity.Length().Should().BeLessThan(1f);
    }

    [Test]
    public void Velocity_HardlySwingsWithAnUnevenStep()
    {
        var (slowest, fastest) = (float.MaxValue, 0f);
        var at = 0f;
        for (var step = 0; step <= 200; step++)
        {
            at += step % 2 == 0 ? 0f : 0.28f;
            _lead.Observe(new Vector2(at, 0f), step * 0.02f);
            if (step < 100)
                continue;
            slowest = MathF.Min(slowest, _lead.Velocity.X);
            fastest = MathF.Max(fastest, _lead.Velocity.X);
        }

        slowest.Should().BeInRange(6f, 7f);
        fastest.Should().BeInRange(7f, 8f);
    }

    [Test]
    public void Velocity_TakesNoTimeForNoMove()
    {
        _lead.Observe(Vector2.Zero, 1f);
        _lead.Observe(new Vector2(3f, 0f), 1f);

        _lead.Velocity.Should().Be(Vector2.Zero);
    }
}
