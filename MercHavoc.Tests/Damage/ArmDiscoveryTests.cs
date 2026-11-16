using System.Linq;
using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class ArmDiscoveryTests
{
    [Test]
    public void Discover_FindsTheTopmostArmTransformOfEachMount()
    {
        var sections = ArmDiscovery.Discover([
            "LowerBody/Torso/Arms/ArmMount_Left/ArmMount_Left_1/TurretMount 0/WeaponMount 0",
            "LowerBody/Torso/Arms/ArmMount_Left/TurretMount 0/WeaponMount 1",
            "LowerBody/Torso/Arms/ArmMount_Right/WeaponMount 3",
            "LowerBody/Torso/TurretMount 2/WeaponMount 2"
        ]);

        sections.Should().Equal(
            new SectionDefinition("arm-left", "LowerBody/Torso/Arms/ArmMount_Left", ArmDiscovery.DefaultShare, ArmDiscovery.DefaultShare),
            new SectionDefinition("arm-right", "LowerBody/Torso/Arms/ArmMount_Right", ArmDiscovery.DefaultShare, ArmDiscovery.DefaultShare));
    }

    [Test]
    public void Discover_NamesUpperArmsAndKeepsNamesUnique()
    {
        var sections = ArmDiscovery.Discover([
            "Torso/LeftUpperArm/LeftLowerArm/WeaponMount 0",
            "Torso/ArmMount_Left_Rear/WeaponMount 1",
            "Torso/ArmMount_Front/WeaponMount 2"
        ]);

        sections.Select(s => s.Name).Should().Equal("arm-left", "arm-left-2", "armmount_front");
    }

    [Test]
    public void Discover_GivesTheArmsThePassThrough() =>
        ArmDiscovery.Discover(["Torso/ArmMount_Left/WeaponMount 0"], passThrough: 0.2).Single().PassThrough.Should().Be(0.2);

    [Test]
    public void Discover_FindsNothingWithoutArms() =>
        ArmDiscovery.Discover(["Hull/Turret/WeaponMount 0"]).Should().BeEmpty();
}
