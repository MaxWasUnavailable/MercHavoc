using FluentAssertions;
using MercHavoc.Core.Maps;

namespace MercHavoc.Tests.Maps;

public class MapPictureTests
{
    private const string Ground = "B88F52", Road = "5C5650", Floor = "807870", Solid = "262222", Rock = "0C0A0A", Water = "2A4A60";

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
    [TestCase(309, 104, Floor)]
    [TestCase(309, 106, Ground)]
    [TestCase(250, 50, Solid)]
    [TestCase(90, 300, Floor)]
    [TestCase(88, 300, Solid)]
    public void Draw_ShowsTheLayout(int x, int y, string colour)
    {
        var layout = MapFixtures.Layout();

        var pixels = MapPicture.Draw(layout, MapFixtures.Shell());

        pixels.Should().HaveCount(400 * 350 * 4);
        var i = (y * 400 + x) * 4;
        $"{pixels[i]:X2}{pixels[i + 1]:X2}{pixels[i + 2]:X2}".Should().Be(colour);
        pixels[i + 3].Should().Be(255);
    }
}
