using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class PictureFitTests
{
    [Test]
    public void FacingUp_ScalesTheTurnedPictureToTheBoxAndKeepsItsShape()
    {
        // A 128x96 drawing facing right stands 96 wide and 128 high once turned to face up.
        var (width, height) = PictureFit.FacingUp(120, 120, 128, 96);

        width.Should().BeApproximately(120, 1e-9);
        height.Should().BeApproximately(90, 1e-9);
    }

    [Test]
    public void FacingUp_IsLimitedByTheBoxWidthForAWidePicture()
    {
        // 32x48 turned is 48 wide and 32 high; a 60x60 box allows 60/48 = 1.25.
        var (width, height) = PictureFit.FacingUp(60, 60, 32, 48);

        width.Should().BeApproximately(40, 1e-9);
        height.Should().BeApproximately(60, 1e-9);
    }

    [TestCase(0, 48)]
    [TestCase(48, 0)]
    public void FacingUp_IsEmptyForAnEmptyPicture(double width, double height)
    {
        PictureFit.FacingUp(60, 60, width, height).Should().Be((0d, 0d));
    }
}
