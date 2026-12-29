using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;

namespace MercHavoc.Tests.Squads;

public class RouteLineTests
{
    [Test]
    public void Simplify_KeepsTheEndsAndTheTurns()
    {
        List<Vector2> way = [new(0, 0), new(1, 0.1f), new(2, 0), new(10, 0), new(10, 1), new(10, 9)];

        RouteLine.Simplify(way, 0.5f);

        way.Should().Equal(new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 9));
    }

    [Test]
    public void Simplify_LeavesAStraightWayAlone([Values(0, 1, 2)] int points)
    {
        var way = Enumerable.Range(0, points).Select(i => new Vector2(i, 0)).ToList();

        RouteLine.Simplify(way, 0.5f);

        way.Should().HaveCount(points);
    }

    [Test]
    public void Dashes_StayWhereTheyAreAsTheUnitDrivesOn()
    {
        List<(Vector2 From, Vector2 To)> before = [], after = [];

        RouteLine.Dashes([new(0, 0), new(100, 0)], 8, 6, 0, 0, before);
        RouteLine.Dashes([new(30, 0), new(100, 0)], 8, 6, 0, 0, after);

        before.Should().EndWith(after.Skip(1));
    }

    [Test]
    public void Dashes_OfWaysAlongTheSameLineFallOnEachOther()
    {
        List<(Vector2 From, Vector2 To)> there = [], back = [];

        RouteLine.Dashes([new(5, 40), new(5, 0), new(100, 0)], 8, 6, 0, 0, there);
        RouteLine.Dashes([new(120, 0), new(5, 0), new(5, 40)], 8, 6, 0, 0, back);

        back.Should().Contain(there.Where(d => d.To.X < 98));
    }

    [Test]
    public void Dashes_GoRoundACornerAndLeaveTheEndsClear()
    {
        List<(Vector2 From, Vector2 To)> dashes = [];

        RouteLine.Dashes([new(0, 0), new(20, 0), new(20, 20)], 8, 4, 5, 6, dashes);

        dashes.Should().Contain(d => d.To.Y == 0).And.Contain(d => d.From.X == 20 && d.To.Y > 0).And.OnlyContain(d => Vector2.Distance(d.From, d.To) <= 8.01f);
        dashes.SelectMany(d => new[] { d.From, d.To }).Should()
            .OnlyContain(p => (p.Y == 0 && p.X >= 4.99f && p.X <= 20) || (p.X == 20 && p.Y <= 14.01f));
    }

    [Test]
    public void Dashes_AreNoneOnAWayShorterThanItsClearEnds()
    {
        List<(Vector2 From, Vector2 To)> dashes = [];

        RouteLine.Dashes([new(0, 0), new(10, 0)], 8, 4, 5, 6, dashes);

        dashes.Should().BeEmpty();
    }

    [Test]
    public void Labels_TakeAFreeCornerOfTheirMark()
    {
        var first = MarkLabels.Place(100, 100, 6, 16, 16, []);
        var second = MarkLabels.Place(104, 100, 6, 16, 16, [first]);

        first.Overlaps(second).Should().BeFalse();
        (first.X, first.Bottom).Should().Be((106d, 100d), "up and to the right comes first");
    }

    [Test]
    public void Labels_TakeTheFirstCorner_WhenNoneIsFree() =>
        MarkLabels.Place(100, 100, 6, 16, 16, [new ScreenBox(0, 0, 200, 200)]).Should().Be(MarkLabels.Place(100, 100, 6, 16, 16, []));
}
