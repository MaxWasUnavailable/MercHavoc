using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadLeadTests
{
    private static readonly Vector2 North = new(0f, 1f);

    private SquadLead _lead = null!;

    [SetUp]
    public void SetUp() => _lead = new SquadLead(Vector2.Zero, North);

    [Test]
    public void Heading_IsTheInitialOneUntilTheLeaderMoves()
    {
        _lead.Observe(new Vector2(1f, 0f), 1f);

        _lead.Heading.Should().Be(North);
    }

    [Test]
    public void Heading_FollowsWhereTheLeaderMoved()
    {
        _lead.Observe(new Vector2(SquadLead.Step, 0f), 1f);

        _lead.Heading.Should().Be(new Vector2(1f, 0f));
    }

    [Test]
    public void IsStill_OnceTheLeaderStoodForTheStillTime()
    {
        _lead.Observe(new Vector2(SquadLead.Step, 0f), 1f);

        _lead.IsStill(1f + SquadLead.StillTime - 0.1f).Should().BeFalse();
        _lead.IsStill(1f + SquadLead.StillTime).Should().BeTrue();
    }

    [Test]
    public void IsStill_WhileTheLeaderOnlyShuffles()
    {
        for (var second = 1; second <= 10; second++)
            _lead.Observe(new Vector2(second % 2, 0f), second);

        _lead.IsStill(10f).Should().BeTrue();
    }

    [Test]
    public void IsStill_NotWhileTheLeaderKeepsMoving()
    {
        for (var second = 1; second <= 10; second++)
            _lead.Observe(new Vector2(0f, second * SquadLead.Step), second * SquadLead.StillTime * 0.9f);

        _lead.IsStill(10f * SquadLead.StillTime * 0.9f).Should().BeFalse();
        _lead.Heading.Should().Be(North);
    }
}
