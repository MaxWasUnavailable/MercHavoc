using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class SectionNamesTests
{
    [TestCase("arm-left", "left arm")]
    [TestCase("arm-right", "right arm")]
    [TestCase("arm-left-2", "left arm 2")]
    [TestCase("turret", "turret")]
    [TestCase("torso-turret", "torso turret")]
    public void Display_NamesASectionForThePlayer(string section, string expected) =>
        SectionNames.Display(section).Should().Be(expected);

    [Test]
    public void Label_HasACapitalOnEachWord() => SectionNames.Label("arm-left-2").Should().Be("Left Arm 2");
}
