using FluentAssertions;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Units;

public class DriveTests
{
    private static readonly Drive Stock = new(1000f, 2f);

    private static Trait Trait(string id, params TraitEffect[] effects) => new(id, id, "", effects);

    [Test]
    public void TopSpeed_IsEngineForceOverWeightTimesDamping_InKilometresPerHour()
    {
        Stock.TopSpeed(25f).Should().Be(72f);
        Stock.TopSpeed(23f).Should().Be(78.3f, "the game rounds to one decimal");
        Stock.WeightChange(25f, 20f).Should().Be(-18f);
        new Drive(1000f, 0f).TopSpeed(25f).Should().Be(0f);
    }

    [Test]
    public void SpeedTraits_ScaleTheEngineForce_AndOtherTraitsDont()
    {
        var plating = Trait("reinforced-plating", new TraitEffect(TraitEffectKind.ChassisStat, 40, ChassisStat.Armor, Added: true),
            new TraitEffect(TraitEffectKind.Speed, -5));
        var loaders = Trait("quick-loaders", new TraitEffect(TraitEffectKind.VehicleModifier, 0.1, Modifier: "ReloadSpeed"));

        var drive = Stock.With([plating, loaders]);

        drive.TopSpeed(25f).Should().Be(68.4f);
        drive.WeightChange(25f, 20f).Should().Be(-17.1f);
        Stock.With([loaders]).Should().Be(Stock);
    }
}
