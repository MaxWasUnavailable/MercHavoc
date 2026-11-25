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
        layout.Pieces.Select(p => p.Id).Should().Equal("hut", "crate");
        layout.Pieces[1].At.Should().BeEquivalentTo(new { X = 100f, Y = 310f }, o => o.ComparingByMembers<Vector2>().Using<float>(c => c.Subject.Should().BeApproximately(c.Expectation, 0.01f)).WhenTypeIs<float>());
        layout.Pieces[1].Rotation.Should().Be(90);
        layout.Buildings[1].X.Should().BeApproximately(90, 0.01f);
    }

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
    [TestCase("[[100, 100], [120, 100], [120, 120], [100, 120]]", "[[100, 100], [120, 100]]", "rock 'rock'")]
    [TestCase("[100, 100], [120, 100]", "[100, 100, 5], [120, 100]", "must be a point")]
    [TestCase("\"name\": \"Quarry\"", "\"name\": null", "'name' is null")]
    [TestCase("\"name\": \"Quarry\"", "\"title\": \"Quarry\"", "title")]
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
    [TestCase("""{ "schemaVersion": 1, "shells": { "M_Town": { "pieces": { "Hut": [10] } } } }""")]
    [TestCase("""{ "schemaVersion": 2, "shells": {} }""")]
    public void ParseShells_ReportsProblems(string json) => MapShellFile.Parse(json).Should().BeEquivalentTo(new { Shells = new { Count = 0 }, Errors = new { Count = 1 } });

    [TestCase(1f, 1f, "wall", "Brick")]
    [TestCase(1f, 1f, "floor", "Slab")]
    [TestCase(3f, 3f, "floor", "Slab")]
    [TestCase(3f, 3f, "wall", null)]
    [TestCase(3f, 1f, "floor", null)]
    [TestCase(3f, 5f, "wall", "Brick")]
    public void Tile_IsWhatTheRowsPaint(float x, float y, string kind, string? tile) => MapFixtures.Layout().Buildings[1].Tile(kind, x, y).Should().Be(tile);

    [Test]
    public void Shipped_HasNoProblems() => MapFixtures.Shipped().Layouts.Should().NotBeEmpty();
}
