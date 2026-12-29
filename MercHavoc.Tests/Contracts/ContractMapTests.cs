using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ContractMapTests
{
    private const double Width = 150;
    private const double Height = 40;

    private static readonly MapArea Bounds = new(new MapPoint(0, 0), new MapPoint(1300, 970));

    [Test]
    public void Pins_FarApart_StandAboveTheirPoints()
    {
        var boxes = Pins([new MapPoint(300, 200), new MapPoint(900, 250)]);

        boxes.Select(b => b.Center).Should().Equal(new MapPoint(300, 240), new MapPoint(900, 290));
    }

    [Test]
    public void Pins_CloseTogether_CoverNeitherEachOtherNorAPoint()
    {
        MapPoint[] points = [new(430, 150), new(445, 170), new(410, 130), new(400, 190), new(430, 60)];

        ShouldBeClear(points, Pins(points));
    }

    [Test]
    public void Pins_KeepClearOfBlockedAreas()
    {
        MapPoint[] points = [new(300, 200)];
        var label = new MapArea(new MapPoint(240, 230), new MapPoint(380, 262));

        var boxes = Pins(points, label);

        ShouldBeClear(points, boxes, label);
        (points[0].X >= boxes[0].Min.X && points[0].X <= boxes[0].Max.X).Should().BeTrue("the box stays over or under its point");
    }

    [Test]
    public void Pins_AtTheMapsCorners_StayWithinIt()
    {
        MapPoint[] points = [new(20, 10), new(1290, 960)];

        Pins(points).Should().OnlyContain(b => b.IsWithin(Bounds));
    }

    [Test]
    public void Pins_WithoutAFreePlace_CoverAsLittleAsTheyCan()
    {
        var label = new MapArea(new MapPoint(0, 0), new MapPoint(1300, 960));

        Pins([new MapPoint(500, 900)], label).Single().Max.Y.Should().BeGreaterThan(960);
    }

    [TestCase(false, 500, TestName = "{m}_OnTheWay_IsOnItsPoint")]
    [TestCase(true, 538, TestName = "{m}_AtItsEnd_IsBesideIt")]
    public void Day(bool end, double x) =>
        ContractMap.Day(new MapPoint(500, 500), end, 60, 26, [], Bounds).Center.Should().Be(new MapPoint(x, 500));

    [Test]
    public void Day_UnderALabel_IsMovedClearOfIt()
    {
        var label = MapArea.Around(new MapPoint(510, 500), 100, 30);

        ContractMap.Day(new MapPoint(500, 500), false, 60, 26, [label], Bounds).Shared(label).Should().Be(0);
    }

    [Test]
    public void Day_AtTheMapsEdge_StaysWithinItAndClearOfThePin()
    {
        var pin = MapArea.Around(new MapPoint(130, 47), 150, 37);

        var mark = ContractMap.Day(new MapPoint(130, 8), true, 60, 26, [pin], Bounds);

        mark.Shared(pin).Should().Be(0);
        mark.IsWithin(Bounds).Should().BeTrue();
    }

    private static MapArea[] Pins(MapPoint[] points, params MapArea[] blocked) =>
        ContractMap.Pins(points, points.Select(_ => Width).ToList(), Height, blocked, Bounds).ToArray();

    private static void ShouldBeClear(MapPoint[] points, MapArea[] boxes, params MapArea[] blocked)
    {
        foreach (var box in boxes)
        {
            boxes.Where(other => other != box).Concat(blocked).Should().OnlyContain(other => box.Shared(other) == 0);
            points.Should().NotContain(p => p.X > box.Min.X && p.X < box.Max.X && p.Y > box.Min.Y && p.Y < box.Max.Y);
        }
    }
}
