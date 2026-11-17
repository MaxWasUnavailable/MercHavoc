using FluentAssertions;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Units;

public class UnitInstanceTests
{
    private static UnitInstance Unit(double condition, params SectionCondition[] sections) =>
        new(1, "Creaker", "mech-guid", condition, UnitLoadout.Empty, sections);

    [TestCase(1.0, 100)]
    [TestCase(0.996, 99)]
    [TestCase(0.29, 29)]
    public void ConditionPercent_RoundsDownSoADamagedHullNeverShowsFull(double condition, int percent) =>
        Unit(condition).ConditionPercent.Should().Be(percent);

    [Test]
    public void Warnings_FlagDestroyedWeaponSectionsAndLowCondition()
    {
        Unit(1, new SectionCondition("arm-left", 0, 0, [], [], []), new SectionCondition("arm-right", 0.5, 1, [], [], [])).DestroyedSections.Should().Equal("arm-left");
        Unit(0.49).HasLowCondition.Should().BeTrue();
        Unit(0.5).HasLowCondition.Should().BeFalse();
    }
}
