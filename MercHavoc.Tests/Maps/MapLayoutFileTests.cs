using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Maps;

namespace MercHavoc.Tests.Maps;

public class MapLayoutFileTests
{
    [Test]
    public void Parse_ReadsALayoutWithItsCompoundsUnfolded()
    {
        var layout = MapFixtures.Layout();

        layout.Should().BeEquivalentTo(new { Id = "quarry", Name = "Quarry", Shell = "M_Town", Width = 400, Height = 350 });
        layout.Spawns.Should().Equal(new Vector2(30, 40));
        layout.Sectors[0].Should().BeEquivalentTo(new { Name = "Sector_Pit", Priority = 2, Connected = new[] { "Sector_Yard" } });
        layout.Targets["Obj_Cargo"].Should().ContainSingle().Which.Rotation.Should().Be(90);
        layout.ClearGround.Should().BeTrue();
        layout.Water.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Id = "dock", Points = new { Count = 4 } });
        layout.Pieces.Select(p => p.Id).Should().Equal("hut", "bridge", "big crate", "crate");
        layout.Pieces[3].At().Should().BeEquivalentTo(new { X = 100f, Y = 310f }, o => o.ComparingByMembers<Vector2>().Using<float>(c => c.Subject.Should().BeApproximately(c.Expectation, 0.01f)).WhenTypeIs<float>());
        layout.Pieces[3].Rotation.Should().Be(90);
        layout.Buildings[1].X.Should().BeApproximately(90, 0.01f);
        layout.Buildings[1].Rotation.Should().Be(90);
        Vector2.Distance(layout.Lines[2].Points[1], new Vector2(100, 310)).Should().BeLessThan(0.01f);
    }

    [Test]
    public void Parse_GivesALampTheGamesSizeAndColourUnlessItHasItsOwn() =>
        MapFixtures.Layout().Lamps.Should().BeEquivalentTo(new[]
        {
            new { Id = "lamp", X = 150f, Y = 60f, Size = 10f, Colour = "#FF7A00" },
            new { Id = "small lamp", X = 170f, Y = 70f, Size = 5f, Colour = "#476EFF" }
        });

    [TestCase("\"name\": \"Hut\"", "\"name\": \"Tower\"", "no piece 'Tower'")]
    [TestCase("\"template\": \"Hut\", \"x\": 0", "\"template\": \"Tower\", \"x\": 0", "no piece 'Tower'")]
    [TestCase("\"name\": \"Track\"", "\"name\": \"Rail\"", "no line 'Rail'")]
    [TestCase("wall:Brick", "wall:Glass", "no tile 'Glass'")]
    [TestCase("\"shell\": \"M_Town\"", "\"shell\": \"M_Harbour\"", "unknown shell 'M_Harbour'")]
    [TestCase("\"name\": \"Pylon\"", "\"name\": \"Mortar\"", "gun 'Mortar' isn't imported")]
    [TestCase("[350, 300]", "[380, 300]", "spawn of sector 'Sector_Pit' (380, 300)")]
    [TestCase("[360, 60]", "[398, 60]", "exit (398, 60)")]
    [TestCase("[380, 200]]", "[410, 200]]", "convoy point (410, 200)")]
    [TestCase("\"spawns\": [[30, 40]]", "\"spawns\": [[200, 230]]", "no sector spawn is 175 or more")]
    [TestCase("\"connected\": [\"Sector_Yard\"]", "\"connected\": [\"Sector_Mill\"]", "unknown sector 'Sector_Mill'")]
    [TestCase("\"defend\": [[100, 250]]", "\"defend\": []", "sector 'Sector_Yard' needs")]
    [TestCase("\"#.#\"", "\"#x#\"", "building 'shed' needs rows")]
    [TestCase("wall:Brick", "roof:Brick", "a legend entry is")]
    [TestCase("\"cell\": 2", "\"cell\": 0.3", "cell of whole wall tiles")]
    [TestCase("\"size\": [20, 10]", "\"size\": [20]", "size is a width and a height")]
    [TestCase("\"#B88F52\"", "\"sand\"", "colours")]
    [TestCase("\"width\": 400", "\"width\": 900", "width and height")]
    [TestCase("[[100, 100], [120, 100], [120, 120], [110, 110], [100, 120]]", "[[100, 100], [120, 100], [120, 100]]", "rock 'rock'")]
    [TestCase("[[300, 10], [340, 10], [340, 30], [300, 30]]", "[[300, 10], [340, 10], [340, 10]]", "water 'dock' (line 19) needs three points or more")]
    [TestCase("[[300, 10], [340, 10], [340, 30], [300, 30]]", "[]", "water 'dock' (line 19) needs three points or more")]
    [TestCase("[340, 10], [340, 30]", "[440, 10], [440, 30]", "water 'dock' (line 19) (440, 10) is off the map")]
    [TestCase("\"spawns\": [[30, 40]]", "\"spawns\": [[320, 20]]", "spawn (320, 20) is on water 'dock' (line 19)")]
    [TestCase("\"spawn\": [[350, 300]]", "\"spawn\": [[320, 45]]", "spawn of sector 'Sector_Pit' (320, 45) must be 20 or more from water 'dock' (line 19)")]
    [TestCase("[380, 200]]", "[320, 25]]","convoy point (320, 25) is on water 'dock'")]
    [TestCase("\"id\": \"dock\", ", "\"id\": \"dock\", \"round\": 1, ", "round")]
    [TestCase("\"clearGround\": true", "\"clearGround\": \"streets\"", "clearGround")]
    [TestCase("\"id\": \"hut\", \"name\": \"Hut\"", "\"id\": \"hut\", \"name\": \"Hut 2\"", "no piece 'Hut 2' (line 26)")]
    [TestCase("\"template\": \"Hut\", \"x\": 0", "\"template\": \"Shed\", \"x\": 0", "no piece 'Shed' (line 36)")]
    [TestCase("[100, 100], [120, 100]", "[100, 100, 5], [120, 100]", "must be a point")]
    [TestCase("\"name\": \"Quarry\"", "\"name\": null", "'name' is null")]
    [TestCase("\"name\": \"Quarry\"", "\"title\": \"Quarry\"", "title")]
    [TestCase("\"x\": 200, \"y\": 100, \"rotation\": 90", "\"at\": [200, 100]", "at")]
    [TestCase("\"cell\": 2, \"legend\": { \"s\"", "\"extent\": [20, 10], \"legend\": { \"s\"", "extent")]
    [TestCase("\"cell\": 2, \"legend\": { \"s\"", "\"tiles\": [\"Slab\"], \"legend\": { \"s\"", "tiles")]
    [TestCase("\"width\": 400", "\"width\": 99999999999999999999999", "'width' is out of range")]
    [TestCase("\"width\": 400", "\"width\": NaN", "'width' is out of range")]
    [TestCase("\"width\": 400", "\"width\": 400.5", "must be a whole number")]
    [TestCase("\"width\": 400", "\"width\": 400, \"width\": 500", "width")]
    [TestCase("\"x\": 200, \"y\": 100", "\"x\": 2000, \"y\": 100", "piece 'hut' (2000, 100) is off the map")]
    [TestCase("\"size\": [20, 10]", "\"size\": [2000, 10]", "building 'floor' is larger")]
    [TestCase("\"scale\": 3", "\"scale\": 300", "piece 'big crate' needs a scale")]
    [TestCase("\"under\": \"Slab\"", "\"under\": \"Gravel\"", "no tile 'Gravel'")]
    [TestCase("[[20, 200], [380, 200]]", "[[20, 200]]", "a convoy or an escort needs two points")]
    [TestCase("\"x\": 120, \"y\": 240", "\"x\": 5, \"y\": 240", "target of 'Obj_Cargo' (5, 240)")]
    [TestCase("\"defend\": [[300, 250]]", "\"defend\": [[395, 250]]", "defend point of sector 'Sector_Pit'")]
    [TestCase("\"name\": \"Sector_Yard\"", "\"name\": \"sector_pit\"", "sector names must be unique")]
    [TestCase("\"Pylon\": \"M_Path\"", "\"Pylon\": \"M_Town\"", "of the shell itself")]
    [TestCase("\"unit\": \"Hauler\"", "\"unit\": \"Barge\"", "line 16: wreck 'wreck' is of unknown unit 'Barge'")]
    [TestCase("\"without\": [\"Cab\"]", "\"without\": [\"Mast\"]", "line 16: wreck 'wreck': the Hauler has no part 'Mast'")]
    [TestCase("\"part\": \"Crane\"", "\"part\": \"Mast\"", "line 16: wreck 'wreck': the Hauler has no part 'Mast'")]
    [TestCase("\"burn\": 0.5", "\"burn\": 2", "needs a burn from 0 to 1")]
    [TestCase("\"tint\": \"#C0B0A0\"", "\"tint\": \"rust\"", "needs a tint")]
    // Field names match whatever their case.
    [TestCase("\"burn\": 0.5", "\"Burn\": 2", "line 16: wreck 'wreck' needs a burn")]
    [TestCase("\"x\": 60, \"y\": 60", "\"x\": 600, \"y\": 60", "wreck 'wreck' (600, 60) is off the map")]
    [TestCase("\"x\": 150, \"y\": 60", "\"x\": 150, \"y\": 360", "line 40: lamp 'lamp' (150, 360) is off the map")]
    [TestCase("\"x\": 150, \"y\": 60", "\"x\": 320, \"y\": 20", "line 40: lamp 'lamp' (320, 20) is on water 'dock' (line 19)")]
    [TestCase("\"size\": 5", "\"size\": 0", "line 41: lamp 'small lamp' needs a size above 0, up to 20")]
    [TestCase("\"size\": 5", "\"size\": 50", "line 41: lamp 'small lamp' needs a size above 0, up to 20")]
    [TestCase("\"colour\": \"#476EFF\"", "\"colour\": \"blue\"", "line 41: lamp 'small lamp' needs a colour as #RRGGBB")]
    [TestCase("\"colour\": \"#476EFF\"", "\"bulb\": \"#476EFF\"", "bulb")]
    public void Parse_RefusesALayoutWithAProblem(string from, string to, string problem)
    {
        MapFixtures.Json.Should().Contain(from);

        var file = MapFixtures.Parse(MapFixtures.Json.Replace(from, to));

        file.Layouts.Should().BeEmpty();
        file.Errors.Should().Contain(e => e.StartsWith("quarry.json: ") && e.Contains(problem));
    }

    [Test]
    public void Parse_LeavesOutOnlyTheLayoutsWithProblems()
    {
        var file = MapFixtures.Parse(("broken.json", "{"), ("quarry.json", MapFixtures.Json), ("second.json", MapFixtures.Json));

        file.Layouts.Should().ContainSingle().Which.Id.Should().Be("quarry");
        file.Errors.Should().HaveCount(2).And.Contain(e => e.StartsWith("broken.json: ")).And.Contain(e => e.StartsWith("second.json: ") && e.Contains("used twice"));
    }

    [TestCase("{")]
    [TestCase("""{ "schemaVersion": 1, "shells": {}, "units": { "Hauler": { "size": [6] } } }""")]
    [TestCase("""{ "schemaVersion": 1, "shells": { "M_Town": { "pieces": { "Hut": [10] } } } }""")]
    [TestCase("""{ "schemaVersion": 1, "shells": { "M_Town": { "pieces": { "Hut": [10, -10] } } } }""")]
    [TestCase("""{ "schemaVersion": 1, "shells": { "M_Town": { "pieces": { "Gate": [10, 5, 10] } } } }""")]
    [TestCase("""{ "schemaVersion": 99999999999999999999999, "shells": {} }""")]
    [TestCase("""{ "schemaVersion": 2, "shells": {} }""")]
    public void ParseShells_ReportsProblems(string json) => MapShellFile.Parse(json).Should().BeEquivalentTo(new { Shells = new { Count = 0 }, Errors = new { Count = 1 } });

    [TestCase(1f, 1f, "wall", "Brick")]
    [TestCase(1f, 1f, "floor", "Slab")]
    [TestCase(3f, 3f, "floor", "Slab")]
    [TestCase(3f, 3f, "wall", null)]
    [TestCase(3f, 1f, "floor", null)]
    [TestCase(3f, 5f, "wall", "Brick")]
    [TestCase(5f, 3f, "window", null)]
    public void Tile_IsWhatTheRowsPaint(float x, float y, string kind, string? tile) => MapFixtures.Layout().Buildings[1].Tile(kind, x, y).Should().Be(tile);

    [Test]
    public void Tile_IsNothingBeyondAShortRow() =>
        MapFixtures.Parse(MapFixtures.Json.Replace("\"# #\"", "\"#\"")).Layouts[0].Buildings[1].Tile("wall", 5, 1).Should().BeNull();

    [TestCase(0, "3,5 4,5")]
    [TestCase(90, "3,4 3,5")]
    public void Paved_IsTheCellsWhoseMiddleItCovers(float rotation, string cells)
    {
        var floor = new MapBuilding { X = rotation == 0 ? 8 : 7, Y = rotation == 0 ? 11 : 10, Rotation = rotation, Size = [4, 2], Legend = new Dictionary<string, string> { ["c"] = "floor:Slab" } };

        string.Join(" ", floor.Paved(2).Select(c => $"{c.X},{c.Y}")).Should().Be(cells);
        floor.Paved(2).Should().OnlyContain(c => c.Tile == "Slab");
    }

    [Test]
    public void Shipped_HasNoProblems() => MapFixtures.Shipped().Layouts.Should().NotBeEmpty();
}
