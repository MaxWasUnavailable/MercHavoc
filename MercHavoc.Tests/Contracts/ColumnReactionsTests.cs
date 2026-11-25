using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ColumnReactionsTests
{
    private static readonly Vector2[] Route = [new(0, 0), new(300, 0), new(600, 0)];

    [Test]
    public void Contact_IsMadeByTheFirstUnitThatSeesOrIsHitOrDestroyed()
    {
        var calm = new ColumnMeeting();

        ColumnContact.MadeBy([]).Should().BeNull();
        ColumnContact.MadeBy([calm, calm]).Should().BeNull();
        ColumnContact.MadeBy([calm, calm with { Sees = true }]).Should().Be(1);
        ColumnContact.MadeBy([calm with { Hit = true }, calm with { Sees = true }]).Should().Be(0);
        ColumnContact.MadeBy([calm, calm, calm with { Destroyed = true }]).Should().Be(2);
    }

    [TestCase(4, 1, false)]
    [TestCase(5, 1, true)]
    [TestCase(10, null, false)]
    public void Reaction_SplitsFromItsDifficultyOn(int difficulty, int? always, bool splits)
    {
        new ContactReaction(SplitFrom: always == null ? null : 5).Splits(difficulty).Should().Be(splits);
    }

    [Test]
    public void Hunters_AreTheEscortsNearestToThePlayer_RoundedUp()
    {
        ColumnContact.Hunters([90, 30, 60, 120], 0.5).Should().Equal(1, 2);
        ColumnContact.Hunters([90, 30, 60], 0.5).Should().Equal(1, 2);
        ColumnContact.Hunters([90], 0.5).Should().Equal(0);
        ColumnContact.Hunters([90, 30], 1).Should().Equal(1, 0);
        ColumnContact.Hunters([90, 30], 0).Should().BeEmpty();
        ColumnContact.Hunters([], 0.5).Should().BeEmpty();
    }

    [Test]
    public void Rear_IsTheHalfWithTheMostWayLeft_RoundedDown()
    {
        ColumnSplit.Rear([300, 500, 400, 350]).Should().BeEquivalentTo([1, 2]);
        ColumnSplit.Rear([300, 500, 400]).Should().Equal(1);
        ColumnSplit.Rear([500]).Should().BeEmpty();
        ColumnSplit.Rear([300, 300]).Should().Equal(1);
    }

    [Test]
    public void Rear_LeavesOutUnitsThatAreNearlyThrough()
    {
        ColumnSplit.Rear([100, 150, 175, 176]).Should().Equal(3);
    }

    [Test]
    public void SecondWay_TakesThePathThatForksOffTheRoute()
    {
        Vector2[] other = [new(600, 400), new(300, 0), new(10, 0)];
        Vector2[] elsewhere = [new(0, 900), new(900, 900)];
        Vector2[] sameEnd = [new(0, 0), new(300, 300), new(600, 100)];
        Vector2[] shorter = [new(0, 0), new(300, 400)];

        var way = ConvoyRoute.SecondWay(Route, [Route, elsewhere, sameEnd, shorter, other], [new(300, 900)], new Vector2(250, 0));

        way.Should().Equal(other.Reverse());
    }

    [Test]
    public void SecondWay_WithoutAFork_IsTheEdgePointFarthestFromTheRoute()
    {
        Vector2[] edges = [new(0, 0), new(300, 250), new(300, -300), new(620, 160), new(-20, 170), new(100, 500)];

        ConvoyRoute.SecondWay(Route, [Route, [new Vector2(0, 0)]], edges, new Vector2(200, 0)).Should().Equal(new Vector2(100, 500));
        ConvoyRoute.SecondWay(Route, [], [new Vector2(900, 0)], new Vector2(200, 0)).Should().Equal([new Vector2(900, 0)], "past the route's end isn't on it");
        ConvoyRoute.SecondWay(Route, [], edges, new Vector2(100, 400)).Should().Equal([new Vector2(300, -300)], "it ends away from the units that take it");
    }

    [TestCase(400, 175, true)]
    [TestCase(400, 174, false)]
    public void SecondWay_IsTakenByUnitsAwayFromItsEnd(float x, float y, bool takes)
    {
        ConvoyRoute.CanTake([new(0, 0), new(400, 0)], new Vector2(x, y)).Should().Be(takes);
        ConvoyRoute.CanTake([], new Vector2(x, y)).Should().BeFalse();
    }

    [Test]
    public void SecondWay_LeavesOutEdgePointsOnTheRoutesWayAndAtItsEnds()
    {
        Vector2[] edges = [new(300, 99), new(600, 174), new(0, -174)];

        ConvoyRoute.SecondWay(Route, [], edges, new Vector2(400, -300)).Should().Equal(new Vector2(0, 0));
        ConvoyRoute.SecondWay(Route, [], [..edges, new Vector2(300, 100)], new Vector2(400, -300)).Should().Equal(new Vector2(300, 100));
    }

    [Test]
    public void SecondWay_WithoutAnEdgePointApart_LeadsBackToTheStart_UnlessTheUnitsAreStillThere()
    {
        Vector2[] edges = [new(100, 0), new(0, 0), new(600, 0), new(550, 100)];

        ConvoyRoute.SecondWay(Route, [Route], edges, new Vector2(180, 0)).Should().Equal(new Vector2(0, 0));
        ConvoyRoute.SecondWay(Route, [Route], edges, new Vector2(170, 0)).Should().BeEmpty();
        ConvoyRoute.SecondWay([], [], edges, new Vector2(250, 0)).Should().BeEmpty();
    }
}
