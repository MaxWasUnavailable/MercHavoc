using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Worlds;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Worlds;

public class WorldTests
{
    private static readonly World World = WorldFixtures.World();

    private static Sector Sector(string id) => World.Sector(id)!;

    [Test]
    public void Way_IsTheShortestWithItsPointsAndDayMarks()
    {
        var way = World.Way(Sector("canyons"), Sector("frozen-wastes"));

        way.Days.Should().Be(4).And.Be(World.Days(Sector("canyons"), Sector("frozen-wastes")));
        way.Sectors.Select(s => s.Id).Should().Equal("canyons", "open-dunes", "fortress-pass", "frozen-wastes");
        way.Points.Should().Equal(new MapPoint(0, 0), new MapPoint(50, 0), new MapPoint(100, 0), new MapPoint(200, 0), new MapPoint(300, 0), new MapPoint(300, 100));
        way.Marks.Should().Equal(new MapPoint(100, 0), new MapPoint(200, 0), new MapPoint(300, 0), new MapPoint(300, 100));
        way.At(0).Should().Be(new MapPoint(0, 0));
        way.At(1.5).Should().Be(new MapPoint(150, 0));
        way.At(9).Should().Be(new MapPoint(300, 100));
    }

    [Test]
    public void Way_SplitsWhereItHasGotTo()
    {
        var way = World.Way(Sector("canyons"), Sector("fortress-pass"));

        var (behind, ahead) = way.Split(1.5);

        behind.Should().Equal(new MapPoint(0, 0), new MapPoint(50, 0), new MapPoint(100, 0), new MapPoint(150, 0));
        ahead.Should().Equal(new MapPoint(150, 0), new MapPoint(200, 0));
        way.Split(0).Ahead.Should().Equal(way.Points);
        way.Split(9).Behind.Should().StartWith(way.Points.Take(3)).And.EndWith(new MapPoint(200, 0));
    }

    [Test]
    public void Way_EndsAtAPlace()
    {
        var way = World.Way(Sector("frozen-wastes"), Sector("fortress-pass"), World.PlaceOf("Crossing", null)!.At);

        way.Points.Should().Equal(new MapPoint(300, 100), new MapPoint(300, 0), new MapPoint(200, 50));
        way.Marks.Should().HaveCount(2).And.EndWith(new MapPoint(200, 50));
    }

    // From (200, 0) to (300, 100), with the water between x = 220 and x = 300.
    [Test]
    public void Way_OverWater_IsHalfwayFromShoreToShoreAfterItsDayAtSea_WhereverItEnds()
    {
        var world = WorldFixtures.Parse(WorldFixtures.Json.Replace("\"way\": [[300, 0]]", "\"way\": [[220, 0], [300, 0]]")).World!;
        var (pass, wastes) = (world.Sector("fortress-pass")!, world.Sector("frozen-wastes")!);
        var atSea = new MapPoint(260, 0);

        var way = world.Way(pass, wastes);

        way.Marks.Should().Equal(atSea, new MapPoint(300, 100));
        way.At(0.5).Should().Be(new MapPoint(230, 0));
        way.Split(1).Behind.Should().Equal(new MapPoint(200, 0), new MapPoint(220, 0), atSea);
        world.Way(wastes, pass).Marks[0].Should().Be(atSea);
        world.Way(wastes, pass, world.PlaceOf("Crossing", null)!.At).Marks[0].Should().Be(atSea);
    }

    [Test]
    public void Way_LeavesItsLineWhereThePlaceIsNearest()
    {
        World.Way(Sector("canyons"), Sector("open-dunes"), new MapPoint(70, 20)).Points
            .Should().Equal(new MapPoint(0, 0), new MapPoint(50, 0), new MapPoint(70, 0), new MapPoint(70, 20));
        var shipped = WorldFixtures.Shipped();
        shipped.Way(shipped.Sector("canyons")!, shipped.Sector("open-dunes")!, shipped.PlaceOf("Dune Gateway", null)!.At).Points
            .Should().NotContain(new MapPoint(330, 190), "that lies past Dune Gateway");
    }

    [Test]
    public void Way_WithinASectorTakesNoDays()
    {
        var way = World.Way(Sector("canyons"), Sector("canyons"), new MapPoint(5, 5));

        way.Days.Should().Be(0);
        way.Sectors.Should().ContainSingle();
        way.Points.Should().Equal(new MapPoint(0, 0), new MapPoint(5, 5));
        way.Marks.Should().BeEmpty();
        way.At(0).Should().Be(new MapPoint(5, 5), "it has arrived at once");
        way.Split(0).Behind.Should().Equal(new MapPoint(0, 0), new MapPoint(5, 5));
    }

    [Test]
    public void Way_BackIsTheSameWay()
    {
        var shipped = WorldFixtures.Shipped();
        foreach (var from in shipped.Sectors)
        foreach (var to in shipped.Sectors)
        {
            var there = shipped.Way(from, to);
            there.Days.Should().Be(shipped.Days(from, to));
            if (from != to)
                shipped.Way(to, from).Points.Reverse().Should().Equal(there.Points);
        }
    }

    [Test]
    public void Document_KeepsTheSector()
    {
        var json = JsonConvert.SerializeObject(WorldDocument.From(new Whereabouts(Sector("open-dunes"))));

        WorldDocument.Read(json, World).Should().Match<WorldRead>(read => read.Place == new Whereabouts(Sector("open-dunes"), null) && read.Problem == null);
    }

    [Test]
    public void Document_WithoutOneTheOutfitStandsInTheStart() =>
        WorldDocument.Read(null, World).Should().Be(new WorldRead(new Whereabouts(World.Start), null));

    [TestCase("nonsense")]
    [TestCase("[]")]
    [TestCase("""{ "SchemaVersion": 2, "Sector": "open-dunes" }""")]
    [TestCase("""{ "SchemaVersion": 1, "Sector": "moon" }""")]
    public void Document_ThatCantBeUsedSaysWhyAndGivesTheStart(string json)
    {
        var read = WorldDocument.Read(json, World);

        read.Place.Should().Be(new Whereabouts(World.Start));
        read.Problem.Should().NotBeNullOrEmpty();
    }
}
