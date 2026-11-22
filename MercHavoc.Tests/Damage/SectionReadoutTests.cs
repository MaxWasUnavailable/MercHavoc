using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class SectionReadoutTests
{
    [Test]
    public void Of_ListsTheHullThenEachSectionWithItsPercentageAndShade()
    {
        var lines = SectionReadout.Of(0.557, [new SectionState("arm-left", 1, 1, [], []), new SectionState("torso-turret", 0.199, 1, [], [])]);

        lines.Should().Equal(
            new ReadoutLine("Hull", "55%", DamageShade.Damaged),
            new ReadoutLine("Left arm", "100%", DamageShade.Healthy),
            new ReadoutLine("Torso turret", "19%", DamageShade.Critical));
    }

    [Test]
    public void Of_ShowsADestroyedPartAsDestroyed()
    {
        var lines = SectionReadout.Of(0, [new SectionState("arm-right", 0, 0, ["mg"], [0])]);

        lines.Should().Equal(
            new ReadoutLine("Hull", "destroyed", DamageShade.Destroyed),
            new ReadoutLine("Right arm", "destroyed", DamageShade.Destroyed));
    }

    [Test]
    public void Of_KeepsAnAlmostDestroyedPartAboveZero()
    {
        SectionReadout.Of(0.004, [])[0].Value.Should().Be("0%");
    }

    [Test]
    public void Of_ShowsAFractionStoredJustBelowItsValueAtItsOwnPercentage()
    {
        SectionReadout.Of(0.29, [])[0].Value.Should().Be("29%");
    }
}
