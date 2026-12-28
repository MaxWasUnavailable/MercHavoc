using FluentAssertions;
using MercHavoc.Core.Items;
using MercHavoc.Core.Traits;

namespace MercHavoc.Tests.Items;

public class StatChangeTests
{
    [TestCase(TraitEffectKind.Magazine, 200, "+200%", true)]
    [TestCase(TraitEffectKind.FireRate, -45, "-45%", false)]
    [TestCase(TraitEffectKind.ReloadTime, 35, "+35%", false)]
    [TestCase(TraitEffectKind.Spread, -20, "-20%", true)]
    [TestCase(TraitEffectKind.Weight, -99, "-90%", true)]
    public void Of_GivesTheChange_AndWhetherItIsForTheBetter(TraitEffectKind kind, double percent, string text, bool better) =>
        StatChange.Of([new TraitEffect(kind, percent)], kind).Should().Be(new StatChange(text, better));

    [Test]
    public void Of_AddsUpTheEffectsOfItsKind()
    {
        TraitEffect[] effects =
        [
            new(TraitEffectKind.Magazine, 50), new(TraitEffectKind.Magazine, 2, Added: true), new(TraitEffectKind.Magazine, -20),
            new(TraitEffectKind.Spread, 40), new(TraitEffectKind.Spread, -40)
        ];

        StatChange.Of(effects, TraitEffectKind.Magazine).Should().Be(new StatChange("+30%, +2", true));
        StatChange.Of(effects, TraitEffectKind.Spread).Should().BeNull();
        StatChange.Of(effects, TraitEffectKind.FireRate).Should().BeNull();
    }

    [Test]
    public void OfReloadRate_TurnsTheTimeIntoARate()
    {
        StatChange.OfReloadRate([new TraitEffect(TraitEffectKind.ReloadTime, -50)]).Should().Be(new StatChange("+100%", true));
        StatChange.OfReloadRate([new TraitEffect(TraitEffectKind.ReloadTime, 100)]).Should().Be(new StatChange("-50%", false));
        StatChange.OfReloadRate([]).Should().BeNull();
    }

    [Test]
    public void OfReload_CountsTheUnitsReloadSpeedIn()
    {
        TraitEffect[] slower = [new(TraitEffectKind.ReloadTime, 150)];

        StatChange.OfReloadTime(slower, 1).Should().Be(new StatChange("+150%", false));
        StatChange.OfReloadTime(slower, 1.25).Should().Be(new StatChange("+100%", false));
        StatChange.OfReloadTime(slower, 2.5).Should().BeNull("both cancel out");
        StatChange.OfReloadRate(slower, 5).Should().Be(new StatChange("+100%", true));
    }

    [Test]
    public void Reversed_CountsTheOtherWay() => new StatChange("+75%", false).Reversed.Should().Be(new StatChange("+75%", true));
}
