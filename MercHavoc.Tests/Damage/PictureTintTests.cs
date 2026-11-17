using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class PictureTintTests
{
    // A 4x4 picture: the top half is the left arm, the bottom half the hull.
    private static readonly PictureMask Mask = new(4, 4, [new SectionArea("arm-left", [new MaskRect(0, 0, 1, 0.5)])]);

    private static readonly PictureShades Shades = new(DamageShade.Damaged, new Dictionary<string, DamageShade> { ["arm-left"] = DamageShade.Destroyed });

    // RGBA32 rows from the bottom, as Unity reads a texture; every pixel the same.
    private static byte[] Picture(byte r, byte g, byte b, byte a)
    {
        var pixels = new byte[4 * 4 * 4];
        for (var i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (r, g, b, a);
        return pixels;
    }

    private static (byte R, byte G, byte B, byte A) Pixel(byte[] pixels, int x, int yFromTop)
    {
        var i = ((3 - yFromTop) * 4 + x) * 4;
        return (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]);
    }

    [Test]
    public void Tint_RecoloursTheLineArtOfEachAreaByItsShade()
    {
        var tinted = PictureTint.Tint(Picture(230, 230, 230, 255), Mask, Shades, false);

        Pixel(tinted, 1, 0).Should().Be(Rgb(PictureTint.LineColor(DamageShade.Destroyed)), "the top half is the destroyed left arm");
        Pixel(tinted, 1, 3).Should().Be(Rgb(PictureTint.LineColor(DamageShade.Damaged)), "the rest is the damaged hull");
    }

    [Test]
    public void Tint_LeavesDarkAndTransparentPixelsAlone()
    {
        PictureTint.Tint(Picture(20, 20, 20, 255), Mask, Shades, false).Should().Equal(Picture(20, 20, 20, 255));
        PictureTint.Tint(Picture(230, 230, 230, 0), Mask, Shades, false).Should().Equal(Picture(230, 230, 230, 0));
    }

    [Test]
    public void Tint_CrossesOutADestroyedSectionWhenAsked()
    {
        var tinted = PictureTint.Tint(Picture(0, 0, 0, 0), new PictureMask(4, 4, [new SectionArea("arm-left", [new MaskRect(0, 0, 1, 1)])]), Shades, true);

        Pixel(tinted, 0, 0).Should().Be(Rgb(PictureTint.CrossColor), "the cross runs corner to corner");
        Pixel(tinted, 3, 0).Should().Be(Rgb(PictureTint.CrossColor));
    }

    [Test]
    public void Shades_FollowTheSectionCondition()
    {
        DamageShades.Of(1).Should().Be(DamageShade.Healthy);
        DamageShades.Of(0.5).Should().Be(DamageShade.Healthy);
        DamageShades.Of(0.49).Should().Be(DamageShade.Damaged);
        DamageShades.Of(0).Should().Be(DamageShade.Destroyed);
        Shades.Of("arm-right").Should().Be(DamageShade.Healthy, "a section without damage is healthy");
        Shades.Key.Should().Be(new PictureShades(DamageShade.Damaged, new Dictionary<string, DamageShade> { ["arm-left"] = DamageShade.Destroyed }).Key);
    }

    private static (byte, byte, byte, byte) Rgb((byte R, byte G, byte B) color) => (color.R, color.G, color.B, 255);

    [Test]
    public void HasVisiblePixels_IsFalseOnlyForFullyTransparentPictures()
    {
        PictureTint.HasVisiblePixels(Picture(255, 255, 255, 0)).Should().BeFalse();
        PictureTint.HasVisiblePixels(Picture(0, 0, 0, 1)).Should().BeTrue();
    }
}
