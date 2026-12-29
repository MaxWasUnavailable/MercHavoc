using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Maps;

namespace MercHavoc.Tests.Maps;

public class MapPictureTests
{
    private const string Ground = "B88F52", Road = "5C5650", Slab = "807870", Solid = "262222", Rock = "0C0A0A", Water = "2A4A60";

    // The hut is 10 by 20 and turned a quarter, the shed's wall and floor stand turned in the yard.
    [TestCase(10, 10, Ground)]
    [TestCase(200, 160, Road)]
    [TestCase(200, 180, Ground)]
    [TestCase(215, 206, Road)]
    [TestCase(255, 252, Solid)]
    [TestCase(257, 250, Ground)]
    [TestCase(110, 105, Rock)]
    [TestCase(102, 114, Rock)]
    [TestCase(110, 116, Ground)]
    [TestCase(121, 110, Ground)]
    [TestCase(320, 20, Water)]
    [TestCase(320, 32, Ground)]
    [TestCase(209, 100, Solid)]
    [TestCase(200, 109, Ground)]
    [TestCase(309, 104, Slab)]
    [TestCase(309, 106, Ground)]
    [TestCase(250, 50, Solid)]
    [TestCase(55, 60, Solid)]
    [TestCase(60, 65, Ground)]
    [TestCase(90, 300, Slab)]
    [TestCase(88, 300, Solid)]
    public void Draw_ShowsTheLayout(int x, int y, string colour)
    {
        var layout = MapFixtures.Layout();

        var pixels = MapPicture.Draw(layout, MapFixtures.Shell(), MapFixtures.ShellFile().Units);

        pixels.Should().HaveCount(400 * 350 * 4);
        var i = (y * 400 + x) * 4;
        $"{pixels[i]:X2}{pixels[i + 1]:X2}{pixels[i + 2]:X2}".Should().Be(colour);
        pixels[i + 3].Should().Be(255);
    }

    [TestCase(100, 100, Ground)]
    [TestCase(200, 100, Road)]
    public void Draw_ShowsTheRoadsOfAPavedGround(int x, int y, string colour)
    {
        var shell = MapFixtures.Shell() with { RoadTiles = ["Tar"] };
        var layout = new MapLayout
        {
            Width = 400, Height = 350, Ground = "#" + Ground, Road = "#" + Road,
            Buildings = [Floor("Slab", 200, 400), Floor("Tar", 200, 20)]
        };

        var pixels = MapPicture.Draw(layout, shell, MapFixtures.ShellFile().Units);

        var i = (y * 400 + x) * 4;
        $"{pixels[i]:X2}{pixels[i + 1]:X2}{pixels[i + 2]:X2}".Should().Be(colour);

        static MapBuilding Floor(string tile, float x, float width) =>
            new() { Template = MapShell.Ground, X = x, Y = 175, Size = [width, 350], Legend = new Dictionary<string, string> { ["c"] = "floor:" + tile } };
    }

    // A gate of 35 by 12 with an opening of 12, turned a quarter.
    [TestCase(200, 172, Solid)]
    [TestCase(200, 178, Ground)]
    [TestCase(200, 188, Ground)]
    [TestCase(200, 194, Solid)]
    public void Draw_ShowsAGateOpen(int x, int y, string colour)
    {
        var shell = MapFixtures.Shell() with { Pieces = new Dictionary<string, IReadOnlyList<float>> { ["Gate"] = [35, 12, 12] } };
        var layout = new MapLayout { Width = 400, Height = 350, Ground = "#" + Ground, Road = "#" + Road, Pieces = [new MapPiece { Name = "Gate", X = 200, Y = 183.5f, Rotation = 90 }] };

        var pixels = MapPicture.Draw(layout, shell, MapFixtures.ShellFile().Units);

        var i = (y * 400 + x) * 4;
        $"{pixels[i]:X2}{pixels[i + 1]:X2}{pixels[i + 2]:X2}".Should().Be(colour);
    }
}
