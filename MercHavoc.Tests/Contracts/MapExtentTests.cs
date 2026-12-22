using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class MapExtentTests
{
    private static readonly MapExtent Map = new(new Vector2(0, 0), new Vector2(350, 200));

    [TestCase(0, 0, true)]
    [TestCase(350, 200, true)]
    [TestCase(-1, 100, false)]
    [TestCase(351, 100, false)]
    [TestCase(100, -1, false)]
    [TestCase(100, 201, false)]
    public void Contains_TheMapAndItsEdge(float x, float y, bool expected) => Map.Contains(new Vector2(x, y)).Should().Be(expected);

    [Test]
    public void Site_StandsOnTheWalkablePointNearestThePlaceInsideTheEdge()
    {
        Map.Site(new Vector2(100, 203), p => p + new Vector2(2, 0)).Should().Be(new Vector2(102, 190));
        Map.Site(new Vector2(-5, 100), p => p).Should().Be(new Vector2(10, 100));
        Map.Site(new Vector2(100, 100), p => p).Should().Be(new Vector2(100, 100));
    }

    [Test]
    public void Site_MovesInwardsWhileTheNearestWalkablePointIsBeyondTheEdge() =>
        Map.Site(new Vector2(175, 203), p => p.Y > 180 ? new Vector2(p.X, 205) : p).Should().Be(new Vector2(175, 180));

    [Test]
    public void Site_StaysInsideTheEdgeWithoutWalkableGroundOnTheWay() =>
        Map.Site(new Vector2(175, 203), _ => new Vector2(175, 205)).Should().Be(new Vector2(175, 190));

    [Test]
    public void Grid_SpreadsPointsOverTheMapInsideTheMargin() =>
        Map.Grid(100, 50).Should().Equal(new Vector2(50, 50), new(50, 150), new(150, 50), new(150, 150), new(250, 50), new(250, 150));
}
