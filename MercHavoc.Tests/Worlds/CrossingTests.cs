using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Worlds;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Worlds;

/// <summary>The shipped legs over water, and where the walker is drawn on its days at sea.</summary>
public class CrossingTests
{
    // The environment variable holding the path of a merc-map outlines output.
    private const string OutlinesVariable = "MERCHAVOC_MAP_OUTLINES";

    // How far the walker's feet are drawn below the point it is at.
    private const double Feet = 12;

    // The crossings, each with a stretch of open sea between its coasts.
    private static readonly IReadOnlyDictionary<(string From, string To), MapArea> Crossings = new Dictionary<(string, string), MapArea>
    {
        [("militia-hq", "frozen-wastes")] = Sea(210, 600, 340, 830),
        [("outskirts", "frozen-wastes")] = Sea(510, 555, 700, 660),
        [("copper-flats", "grand-harbour")] = Sea(1010, 270, 1190, 370),
        [("frozen-wastes", "white-shelf")] = Sea(705, 745, 798, 788),
        [("grand-harbour", "white-shelf")] = Sea(1000, 535, 1200, 690)
    };

    private static readonly World World = WorldFixtures.Shipped();

    [Test]
    public void Shipped_LegsOverWater() =>
        World.Legs.Where(l => l.Water).Select(l => (l.From.Id, l.To.Id)).Should().BeEquivalentTo(Crossings.Keys, "the bridge to the Grand Harbour is land");

    [Test]
    public void Shipped_TheWalkerIsOnOpenSea_OnEachDayAtSeaOfEveryTrip()
    {
        var days = DaysAtSea().ToList();

        days.Select(d => (d.From, d.To)).Distinct().Should().HaveCount(2 * Crossings.Count, "every crossing is made both ways");
        days.Where(d => !Holds(SeaOf(d.From, d.To), d.At) || !Holds(SeaOf(d.From, d.To), Below(d.At))).Should().BeEmpty();
    }

    [Test]
    [Explicit("Reads the map's outlines from a merc-map outlines output named by " + OutlinesVariable)]
    public void Shipped_NoSectorIsDrawnWhereTheWalkerIsAtSea()
    {
        if (Environment.GetEnvironmentVariable(OutlinesVariable) is not { Length: > 0 } path)
        {
            Assert.Ignore($"Set {OutlinesVariable} to the path of a merc-map outlines output (map-outlines.json) to check the crossings.");
            return;
        }

        var map = JsonConvert.DeserializeAnonymousType(File.ReadAllText(path), new { size = new double[2], lines = new List<List<MapPoint>>() })!;
        var areas = MapAreas.Find(map.lines, new MapPoint(map.size[0], map.size[1]));

        World.Sectors.SelectMany(s => s.Areas).Where(point => areas.At(point) == null).Should().BeEmpty();
        DaysAtSea().SelectMany(d => new[] { d.At, Below(d.At) }).Where(point => areas.At(point) != null).Should().BeEmpty();
        Crossings.Values.SelectMany(Grid).Where(point => areas.At(point) != null).Should().BeEmpty("the stretches of sea above are clear of land");
    }

    // Each day at sea of the trips from every sector to every other one and to every map in it, with the crossing it is on.
    private static IEnumerable<(string From, string To, MapPoint At)> DaysAtSea() =>
        from start in World.Sectors
        from end in World.Sectors
        where start != end
        from place in end.Places.Select(p => (MapPoint?)p.At).Prepend(null)
        let way = World.Way(start, end, place)
        from day in Enumerable.Range(0, way.Days + 1)
        where way.IsOnWater(day)
        let left = way.SectorAt(day)
        select (left.Id, way.Sectors.SkipWhile(s => s != left).ElementAt(1).Id, way.At(day));

    private static MapArea SeaOf(string from, string to) => Crossings.TryGetValue((from, to), out var sea) ? sea : Crossings[(to, from)];

    private static MapPoint Below(MapPoint at) => new(at.X, at.Y - Feet);

    private static bool Holds(MapArea area, MapPoint at) => at.X >= area.Min.X && at.X <= area.Max.X && at.Y >= area.Min.Y && at.Y <= area.Max.Y;

    private static MapArea Sea(double left, double bottom, double right, double top) => new(new MapPoint(left, bottom), new MapPoint(right, top));

    private static IEnumerable<MapPoint> Grid(MapArea area) =>
        from x in Enumerable.Range(0, 21)
        from y in Enumerable.Range(0, 21)
        select new MapPoint(area.Min.X + x * (area.Max.X - area.Min.X) / 20, area.Min.Y + y * (area.Max.Y - area.Min.Y) / 20);
}
