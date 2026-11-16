using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ConvoyRouteTests
{
    private static readonly Vector2 Player = new(0, 0);

    [Test]
    public void Plan_DrivesTheLongestEscortPath_FromItsEndFarthestFromThePlayer()
    {
        IReadOnlyList<Vector2> shortPath = [new(300, 0), new(400, 0)];
        IReadOnlyList<Vector2> longPath = [new(10, 0), new(200, 0), new(500, 0)];

        var route = ConvoyRoute.Plan([shortPath, longPath], [new(-900, 0), new(900, 0)], Player);

        route.Should().Equal(new Vector2(500, 0), new Vector2(200, 0), new Vector2(10, 0));
    }

    [Test]
    public void Plan_TakesATwoPointEscortPath()
    {
        ConvoyRoute.Plan([[new Vector2(10, 0), new Vector2(400, 0)]], [], Player).Should().Equal(new Vector2(400, 0), new Vector2(10, 0));
    }

    [Test]
    public void Plan_WithoutAnEscortPath_CrossesBetweenTheFarthestEdgePointsAwayFromThePlayer()
    {
        // (100, 0) and (-900, 0) are farthest apart, but (100, 0) is too close to the player to start or end at; the start
        // is the farther of the pair left.
        Vector2[] edges = [new(100, 0), new(-900, 0), new(-400, 500)];

        var route = ConvoyRoute.Plan([], edges, Player);

        route.Should().Equal(new Vector2(-900, 0), new Vector2(-400, 500));
    }

    [Test]
    public void Plan_UsesTwoEdgePointsAwayFromThePlayer_OverACloserOneFartherApart()
    {
        Vector2[] edges = [new(180, 0), new(0, 180), new(-170, 0)];

        ConvoyRoute.Plan([], edges, Player).Should().Equal(new Vector2(180, 0), new Vector2(0, 180));
    }

    [Test]
    public void Plan_IsEmptyWhenNoRouteCanBeMade()
    {
        ConvoyRoute.Plan([[new Vector2(5, 5)]], [new(300, 0)], Player).Should().BeEmpty();
        ConvoyRoute.Plan([], [new(300, 0), new(300, 0)], Player).Should().BeEmpty();
    }

    [Test]
    public void Progress_DrivesPointByPoint_AndArrivesAtTheLast()
    {
        var progress = new RouteProgress([new(0, 0), new(100, 0), new(200, 0)]);

        progress.Update(new Vector2(50, 0));
        progress.Destination.Should().Be(new Vector2(0, 0));

        progress.Update(new Vector2(2, 0));
        progress.Destination.Should().Be(new Vector2(100, 0));
        progress.Arrived.Should().BeFalse();

        progress.Update(new Vector2(195, 0));
        progress.Arrived.Should().BeFalse("it passed (100, 0) without reaching it");

        progress.Update(new Vector2(98, 0));
        progress.Update(new Vector2(190, 5));
        progress.Arrived.Should().BeTrue();
        progress.Destination.Should().Be(new Vector2(200, 0));
    }

    [Test]
    public void EscortSlot_FlanksAndTrailsTheLeadAlongItsHeading()
    {
        var lead = new Vector2(100, 100);
        var north = new Vector2(0, 1);

        var slots = new[] { 0, 1, 2 }.Select(i => EscortFormation.Slot(lead, north, i)).ToList();

        slots[0].Y.Should().BeLessThan(lead.Y);
        slots[0].X.Should().BeLessThan(lead.X);
        slots[1].X.Should().BeGreaterThan(lead.X);
        slots[2].X.Should().BeApproximately(lead.X, 0.01f);
        slots[2].Y.Should().BeLessThan(slots[0].Y);
        slots.Should().OnlyHaveUniqueItems();
    }

    [Test]
    public void EscortSlot_PutsTheFourthAndFifthAhead_AndTheSeventhOnASecondRing()
    {
        var lead = new Vector2(100, 100);
        var north = new Vector2(0, 1);

        EscortFormation.Slot(lead, north, 3).Y.Should().BeGreaterThan(lead.Y);
        EscortFormation.Slot(lead, north, 4).Y.Should().BeGreaterThan(lead.Y);
        (EscortFormation.Slot(lead, north, 6) - lead).Should().Be((EscortFormation.Slot(lead, north, 0) - lead) * 2);
    }
}
