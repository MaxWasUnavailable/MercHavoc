using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Worlds;

namespace MercHavoc.Tests.Worlds;

public class MapAreasTests
{
    private static readonly MapPoint Corner = new(400, 300);

    private static readonly MapPoint[] Island = Line(50, 200, 100, 200, 100, 250, 50, 250, 50, 200);

    [Test]
    public void At_FindsTheAreasOnBothSidesOfALineThatStopsShort()
    {
        // A closed coast, and a border that ends 4 before its right side.
        var areas = Find(Line(100, 50, 300, 50, 300, 150, 100, 150, 100, 50), Line(200, 50, 200, 100, 296, 100));

        areas.At(new MapPoint(250, 75))!.Size.Should().BeApproximately(100 * 50, 1);
        areas.At(new MapPoint(150, 75))!.Size.Should().BeApproximately(200 * 100 - 100 * 50, 1);
    }

    [Test]
    public void At_ALineThatStopsFarFromAnother_EnclosesNothing()
    {
        var areas = Find(Line(100, 50, 300, 50, 300, 150, 100, 150, 100, 50), Line(200, 50, 200, 100, 280, 100));

        areas.At(new MapPoint(250, 75)).Should().BeSameAs(areas.At(new MapPoint(150, 75))).And.NotBeNull();
    }

    [Test]
    public void At_FindsAnAreaClosedByTheFrame()
    {
        // From the left side to the bottom, each end a little short of it.
        var areas = Find(Line(5, 100, 100, 100, 100, 8));

        areas.At(new MapPoint(50, 50))!.Corners.Should().BeEquivalentTo(Line(0, 0, 100, 0, 100, 100, 0, 100), o => o.WithoutStrictOrdering());
    }

    [Test]
    public void At_APointOnAnIsland_IsTheIslandAndNotTheLakeAroundIt()
    {
        var areas = Find(Line(20, 150, 150, 150, 150, 280, 20, 280, 20, 150), Island);

        areas.At(new MapPoint(75, 225))!.Size.Should().BeApproximately(50 * 50, 1);
        areas.At(new MapPoint(125, 175))!.Size.Should().BeApproximately(130 * 130, 1);
        areas.All.Should().HaveCount(2);
    }

    [Test]
    public void At_APointInNoArea_IsNull()
    {
        Find(Island).At(new MapPoint(300, 100)).Should().BeNull("the open sea is no area");
        Find(Island).At(new MapPoint(500, 100)).Should().BeNull();
        Find().At(new MapPoint(75, 225)).Should().BeNull("a map without lines has no areas");
    }

    [Test]
    public void Triangles_CoverAnAreaThatBendsInwards()
    {
        // A corner on a straight side, and two bends inwards.
        var area = new OutlinedArea(Line(0, 0, 50, 0, 100, 0, 100, 100, 50, 30, 0, 100));

        var triangles = area.Triangles();

        Enumerable.Range(0, triangles.Count / 3)
            .Sum(i => new OutlinedArea(triangles.Skip(i * 3).Take(3).Select(c => area.Corners[c]).ToList()).Size)
            .Should().BeApproximately(area.Size, 0.001);
    }

    private static MapAreas Find(params MapPoint[][] lines) => MapAreas.Find(lines, Corner);

    private static MapPoint[] Line(params double[] values) =>
        Enumerable.Range(0, values.Length / 2).Select(i => new MapPoint(values[i * 2], values[i * 2 + 1])).ToArray();
}
