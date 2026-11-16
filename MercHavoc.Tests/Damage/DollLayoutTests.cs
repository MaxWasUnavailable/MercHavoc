using System.Linq;
using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class DollLayoutTests
{
    [Test]
    public void Of_PlacesTheHullBetweenTheArmsAndOtherSectionsBelow()
    {
        var doll = DollLayout.Of(["torso-turret", "arm-right", "arm-left"]);

        doll.Parts.Select(p => p.Section).Should().Equal("arm-left", null, "arm-right", "torso-turret");
        var (left, hull, right, turret) = (doll.Parts[0], doll.Parts[1], doll.Parts[2], doll.Parts[3]);
        left.X.Should().Be(0);
        hull.X.Should().BeGreaterThan(left.X + left.Width);
        right.X.Should().BeGreaterThan(hull.X + hull.Width);
        (right.X + right.Width).Should().Be(doll.Width);
        left.Vertical.Should().BeTrue();
        turret.Vertical.Should().BeFalse();
        turret.Y.Should().BeGreaterThan(hull.Y + hull.Height);
        turret.Width.Should().Be(doll.Width);
        (turret.Y + turret.Height).Should().Be(doll.Height);
    }

    [Test]
    public void Of_KeepsBothArmBoxesForAVehicleWithOneArm()
    {
        DollLayout.Of(["arm-left"]).Parts.Select(p => p.Section).Should().Equal("arm-left", null, "arm-right");
    }

    [Test]
    public void Of_GivesTheHullTheFullWidthWithoutArms()
    {
        var doll = DollLayout.Of(["turret"]);

        doll.Parts[0].Section.Should().BeNull();
        doll.Parts[0].Width.Should().Be(doll.Width);
        doll.Parts[1].Section.Should().Be("turret");
    }
}
