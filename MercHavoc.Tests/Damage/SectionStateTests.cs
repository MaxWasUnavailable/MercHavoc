using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class SectionStateTests
{
    [Test]
    public void Of_StoresFractionsAndKeepsItemsOnlyWhenDestroyed()
    {
        SectionState.Of("arm-left", 30, 120, 5, 20, ["gun"], [0])
            .Should().BeEquivalentTo(new { Section = "arm-left", Structure = 0.25, Armor = 0.25, Destroyed = false, Items = new string[0], Mounts = new int[0] });
        SectionState.Of("arm-left", 0, 120, 0, 20, ["gun"], [0])
            .Should().BeEquivalentTo(new { Structure = 0.0, Destroyed = true, Items = new[] { "gun" }, Mounts = new[] { 0 } });
    }

    [Test]
    public void Of_TreatsMissingArmorAsIntact() =>
        SectionState.Of("arm-left", 120, 120, 0, 0, [], []).Armor.Should().Be(1);
}
