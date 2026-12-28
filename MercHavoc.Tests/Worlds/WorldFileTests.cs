using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Contracts;

namespace MercHavoc.Tests.Worlds;

public class WorldFileTests
{
    [Test]
    public void Parse_ReadsSectorsHoldersAndPlaces()
    {
        var world = WorldFixtures.World();

        world.Start.Id.Should().Be("canyons");
        world.Holders.Select(h => (h.Id, h.Label)).Should().Equal(("hive", "HIVE"), ("militia", "Militia"));
        world.HolderOf("haven").Should().BeSameAs(world.HolderOf("industrial")).And.NotBeNull();
        world.HolderOf("broker").Should().BeNull();
        var dunes = world.Sector("open-dunes")!;
        dunes.Holder.Id.Should().Be("militia");
        dunes.Contest.Should().Be(new SectorContest(world.HolderOf("haven")!, 5));
        dunes.Home.Should().BeFalse();
        world.Sector("canyons")!.Areas.Should().Equal(new MapPoint(10, 10), new MapPoint(20, 10));
        world.SectorOf("Crossing", null)!.Id.Should().Be("fortress-pass");
        world.PlaceOf("Quarry", "quarry")!.At.Should().Be(new MapPoint(7, 7));
        world.SectorOf("Moon", null).Should().BeNull();
    }

    [TestCase("\"map\": \"Crossing\"", "\"map\": \"Small Town\"", "'Small Town' in more than one place: canyons, fortress-pass")]
    [TestCase("\"map\": \"Crossing\"", "\"map\": \"Crossing\", \"layout\": \"quarry\"", "either a map or a layout")]
    [TestCase("\"holder\": \"hive\", \"home\": true", "\"holder\": \"hive\"", "one home of 'hive', not 0")]
    [TestCase("\"desert\", \"holder\": \"hive\"", "\"desert\", \"holder\": \"hive\", \"home\": true", "one home of 'hive', not 2")]
    [TestCase("\"holder\": \"militia\", \"contest\"", "\"holder\": \"militia\", \"home\": true, \"contest\"", "a home never changes hands")]
    [TestCase("\"by\": \"hive\"", "\"by\": \"militia\"", "hostile to 'militia'")]
    [TestCase("\"by\": \"hive\"", "\"by\": \"broker\"", "not 'broker'")]
    [TestCase("\"front\": 5", "\"front\": 10", "from 1 to 9")]
    [TestCase("\"start\": \"canyons\"", "\"start\": \"moon\"", "'moon'")]
    [TestCase("\"id\": \"fortress-pass\"", "\"id\": \"open-dunes\"", "'open-dunes' is used twice")]
    [TestCase("\"biome\": \"snow\"", "\"biome\": \"ice\"", "not 'ice'")]
    [TestCase("\"areas\": [[310, 10]]", "\"areas\": []", "a point in each area")]
    [TestCase("\"stand\": [300, 100]", "\"stand\": [300]", "[x, y]")]
    [TestCase("[\"canyons\", \"frozen-wastes\"], \"days\": 5", "[\"canyons\", \"moon\"], \"days\": 5", "two sectors")]
    [TestCase("[\"canyons\", \"frozen-wastes\"], \"days\": 5", "[\"canyons\", \"frozen-wastes\"], \"days\": 0", "at least 1")]
    [TestCase("[\"canyons\", \"frozen-wastes\"], \"days\": 5", "[\"open-dunes\", \"canyons\"], \"days\": 5", "canyons and open-dunes more than once")]
    [TestCase("\"snow\"", "\"snow\", \"colour\": \"white\"", "colour")]
    [TestCase("\"snow\"", "\"snow\", \"market\": { \"slots\": { \"tanks\": 1 } }", "not 'tanks'")]
    [TestCase("\"snow\"", "\"snow\", \"market\": { \"weights\": { \"Rocket\": -1 } }", "below 0 for 'Rocket'")]
    public void Parse_ReportsProblems(string from, string to, string problem)
    {
        WorldFixtures.Json.Should().Contain(from);

        var file = WorldFixtures.Parse(WorldFixtures.Json.Replace(from, to));

        file.World.Should().BeNull();
        file.Errors.Should().Contain(e => e.Contains(problem));
    }

    [Test]
    public void Parse_ReportsASectorNoLegReaches()
    {
        var file = WorldFixtures.Parse(WorldFixtures.Json
            .Replace("\"between\": [\"fortress-pass\", \"frozen-wastes\"]", "\"between\": [\"fortress-pass\", \"canyons\"]")
            .Replace("{ \"between\": [\"canyons\", \"frozen-wastes\"], \"days\": 5 }", ""));

        file.World.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().StartWith("line 12:").And.Contain("'frozen-wastes' is reached by no leg");
    }

    [Test]
    public void Parse_LeavesOutOnlyThePlaceOfALayoutThereIsnt()
    {
        var file = WorldFixtures.Parse(WorldFixtures.Json.Replace("\"quarry\"", "\"mine\""));

        file.Errors.Should().ContainSingle().Which.Should().Contain("'mine'");
        file.World!.Sector("canyons")!.Places.Select(p => p.Map).Should().Equal("Small Town", "Checkpoint");
    }

    [Test]
    public void Contracts_LeaveOutATemplateWhoseMapHasNoPlace()
    {
        var file = ContractFixtures.Parse(ContractFixtures.Json.Replace("\"map\": \"Dune Gateway\"", "\"map\": \"Moon\""));

        file.Errors.Should().ContainSingle().Which.Should().Contain("template 'gateway-raid': its map 'Moon' has no place");
        file.Content!.Template("town-sweep")!.Region.Should().Be("Canyons");
    }

    // The plan's sectors in the order of its table.
    private static readonly string[] Order =
    [
        "militia-hq", "canyons", "outskirts", "open-dunes", "foundry-belt", "fortress-pass", "southern-district", "far-shore", "copper-flats", "frozen-wastes",
        "grand-harbour", "white-shelf"
    ];

    [TestCase("militia-hq", 0, 1, 2, 2, 3, 3, 4, 4, 5, 2, 5, 4)]
    [TestCase("canyons", 1, 0, 1, 1, 2, 2, 3, 3, 4, 3, 4, 5)]
    [TestCase("outskirts", 2, 1, 0, 1, 1, 2, 2, 2, 3, 2, 3, 4)]
    [TestCase("open-dunes", 2, 1, 1, 0, 2, 1, 2, 3, 3, 3, 4, 5)]
    [TestCase("foundry-belt", 3, 2, 1, 2, 0, 2, 1, 1, 2, 3, 2, 4)]
    [TestCase("fortress-pass", 3, 2, 2, 1, 2, 0, 1, 3, 2, 4, 4, 6)]
    [TestCase("southern-district", 4, 3, 2, 2, 1, 1, 0, 2, 1, 4, 3, 5)]
    [TestCase("far-shore", 4, 3, 2, 3, 1, 3, 2, 0, 3, 4, 1, 3)]
    [TestCase("copper-flats", 5, 4, 3, 3, 2, 2, 1, 3, 0, 5, 2, 4)]
    [TestCase("frozen-wastes", 2, 3, 2, 3, 3, 4, 4, 4, 5, 0, 4, 2)]
    [TestCase("grand-harbour", 5, 4, 3, 4, 2, 4, 3, 1, 2, 4, 0, 2)]
    [TestCase("white-shelf", 4, 5, 4, 5, 4, 6, 5, 3, 4, 2, 2, 0)]
    public void Shipped_DaysBetweenSectors(string from, params int[] days)
    {
        var world = WorldFixtures.Shipped();

        world.Sectors.Select(s => s.Id).Should().BeEquivalentTo(Order);
        Order.Select(to => world.Days(world.Sector(from)!, world.Sector(to)!)).Should().Equal(days);
    }

    [Test]
    public void Shipped_StartsAsPlanned()
    {
        var world = WorldFixtures.Shipped();

        world.Start.Id.Should().Be("canyons");
        world.Holders.Select(h => h.Label).Should().BeEquivalentTo("Militia", "HIVE", "Coalition", "UEE");
        world.Sectors.Where(s => s.Home).Select(s => (s.Id, s.Holder.Id)).Should()
            .BeEquivalentTo(new[] { ("militia-hq", "militia"), ("white-shelf", "hive"), ("copper-flats", "coalition"), ("grand-harbour", "uee") });
        world.Sectors.Where(s => s.Contest != null).Select(s => (s.Id, s.Contest!.By.Id)).Should()
            .BeEquivalentTo(new[] { ("foundry-belt", "hive"), ("open-dunes", "coalition") });
    }

    [Test]
    public void Shipped_EveryTemplateLiesInASector()
    {
        var world = WorldFixtures.Shipped();
        var templates = ContractFixtures.Shipped().Content!.Templates;

        templates.Should().OnlyContain(t => t.Region == world.SectorOf(t.Map, t.Layout)!.Name);
        new HashSet<string>(templates.Select(t => t.Region)).Should().Contain(["Foundry Belt", "Far Shore", "Copper Flats", "White Shelf", "Southern District"]);
    }
}
