using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Maps;

namespace MercHavoc.Tests.Maps;

public class SootTests
{
    private const int Size = 48;

    [Test]
    public void Burn_DarkensUnevenlyAndLeavesClearPixelsClear()
    {
        var picture = Picture();

        var burnt = Soot.Burn(picture, Size, Size, 1, 5);

        var kept = Enumerable.Range(0, Size * Size).Where(i => burnt[i * 4 + 3] > 0).ToList();
        kept.Should().HaveCountGreaterThan(Size * Size / 3).And.OnlyContain(i => picture[i * 4 + 3] > 0 && burnt[i * 4] < picture[i * 4]);
        kept.Select(i => (int)burnt[i * 4]).Min().Should().BeLessThan(30);
        kept.Select(i => (int)burnt[i * 4]).Max().Should().BeGreaterThan(80);
    }

    [Test]
    public void Burn_IsTheSameForASeedAndNothingWithoutFire()
    {
        var picture = Picture();

        Soot.Burn(picture, Size, Size, 0, 5).Should().Equal(picture);
        Soot.Burn(picture, Size, Size, 0.8f, 5).Should().Equal(Soot.Burn(picture, Size, Size, 0.8f, 5)).And.NotEqual(Soot.Burn(picture, Size, Size, 0.8f, 6));
    }

    [Test]
    public void Burn_LeavesOutlinesBlack()
    {
        byte[] outline = [12, 10, 10, 255];
        var picture = Enumerable.Repeat(outline, Size * Size).SelectMany(p => p).ToArray();

        var burnt = Soot.Burn(picture, Size, Size, 1, 5);

        Enumerable.Range(0, Size * Size).Should().OnlyContain(i => burnt[i * 4] == 12);
    }

    // A plate of one colour with clear pixels to its left.
    private static byte[] Picture() => Enumerable.Range(0, Size * Size).SelectMany(i => i % Size < 8 ? new byte[4] : [180, 160, 140, 255]).ToArray();
}
