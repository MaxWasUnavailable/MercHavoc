using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class TransformPathTests
{
    [TestCase("Body/LowerBody/Torso/Arms/ArmMount_Left", "Torso/Arms/ArmMount_Left", true)]
    [TestCase("Body/LowerBody/Torso/Arms/ArmMount_Left", "Body/LowerBody/Torso/Arms/ArmMount_Left", true)]
    [TestCase("Body/Torso/Arms/ArmMount_Left_1", "ArmMount_Left", false)]
    [TestCase("Body/Torso/Arms/ArmMount_Left", "Arms/ArmMount_Left/WeaponMount 0", false)]
    public void EndsWith_ComparesWholeSegments(string path, string suffix, bool expected) =>
        TransformPath.EndsWith(path, suffix).Should().Be(expected);
}
