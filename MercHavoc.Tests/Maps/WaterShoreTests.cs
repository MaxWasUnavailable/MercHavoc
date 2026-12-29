using System;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Maps;

namespace MercHavoc.Tests.Maps;

public class WaterShoreTests
{
    private static readonly WaterShore Shore = new(new MapWater { Points = [new(20, 20), new(180, 20), new(180, 50), new(20, 50)] });

    [Test]
    public void Tiles_AreThoseTheShoreReachesOnTheMap() =>
        Shore.Tiles(150, 200).Should().BeEquivalentTo([(0, 0), (1, 0), (2, 0)]);

    // Open water and dry ground show as they are, the water at its edge is dark, the ground beside it a little.
    [TestCase(40f, 35f, 0, 0)]
    [TestCase(40f, 60f, 0, 0)]
    [TestCase(40f, 49.8f, 180, 255)]
    [TestCase(40f, 50.1f, 20, 120)]
    public void Paint_CoversTheEdgeAlone(float x, float y, int least, int most) =>
        ((int)Shore.Paint(0, 0)[((int)(y * WaveField.PerUnit) * WaterShore.TilePixels + (int)(x * WaveField.PerUnit)) * 4 + 3]).Should().BeInRange(least, most);

    [Test]
    public void WaveField_RepeatsWithoutASeam()
    {
        var field = new WaveField(1, 20, 4, 16, 90, 20);

        var steps = Enumerable.Range(0, WaveField.Size).Select(x => Math.Abs(field[x, WaveField.Size] - field[x, WaveField.Size - 1])).ToList();

        field[3, 5].Should().Be(field[3 - WaveField.Size, 5 + WaveField.Size]);
        steps.Max().Should().BeLessThan(0.5f);
    }
}
