using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Traits;

public class TraitRulesTests
{
    private const string Mech = "mech-guid";

    private static readonly RepairRates Rates = new(1000, 200, 1, 3, 4000, 10);

    private static Trait Trait(string id, params TraitEffect[] effects) => new(id, id, "", effects);

    private static UnitInstance Unit(double condition = 1, params Trait[] traits) =>
        new(1, "Creaker", Mech, condition, UnitLoadout.Empty, [new SectionCondition("arm-left", 0, 0, [], [], [])],
            changes: new ChassisChanges([], [], UnitLoadout.Empty, traits));

    [Test]
    public void RepairCostTraits_ScaleEveryLineButNotTheDays()
    {
        var cheap = Trait("common-parts", new TraitEffect(TraitEffectKind.RepairCost, -25));

        var stock = RepairQuote.For(Unit(0.5), Rates);
        var quote = RepairQuote.For(Unit(0.5, cheap), Rates);

        stock.Lines.Should().Equal(new RepairLine("arm-left", 1200, 3), new RepairLine(RepairQuote.Hull, 2000, 5));
        quote.Lines.Should().Equal(new RepairLine("arm-left", 900, 3), new RepairLine(RepairQuote.Hull, 1500, 5));
    }

    [Test]
    public void UpkeepTraits_ScaleTheUnitsShareOfTheMonthlyUpkeep()
    {
        var upkeep = new UpkeepRates(8000, 2500, new Dictionary<string, int> { [Mech] = 3000 });
        var costly = Trait("fussy", new TraitEffect(TraitEffectKind.Upkeep, 15), new TraitEffect(TraitEffectKind.RepairCost, 10));
        var cheap = Trait("cheap-to-run", new TraitEffect(TraitEffectKind.Upkeep, -20));

        upkeep.ForUnit(Unit(1, costly)).Should().Be(3450);
        upkeep.ForUnit(Unit(1, costly, cheap)).Should().Be(2850);
        upkeep.Monthly([Unit(), Unit(1, cheap)]).Amount.Should().Be(8000 + 3000 + 2400);
    }

    [Test]
    public void PassThroughTraits_ScaleTheSectionsShareUpToTheCap()
    {
        var shock = Trait("shock-mounts", new TraitEffect(TraitEffectKind.SectionPassThrough, 50));
        var exposed = Trait("exposed-mounts", new TraitEffect(TraitEffectKind.SectionPassThrough, -50));

        TraitRules.PassThrough([], 0.1).Should().Be(0.1);
        TraitRules.PassThrough([shock], 0.1).Should().BeApproximately(0.15, 1e-9);
        TraitRules.PassThrough([exposed], 0.1).Should().BeApproximately(0.05, 1e-9);
        TraitRules.PassThrough([shock, shock, shock], 0.5).Should().Be(TraitRules.MaxPassThrough);
    }

    [Test]
    public void Factor_AddsThePercentagesOfOneStatAndKeepsAFloor_AndAmountsAddSeparately()
    {
        Trait[] traits =
        [
            Trait("plating", new TraitEffect(TraitEffectKind.ChassisStat, 15, ChassisStat.Armor), new TraitEffect(TraitEffectKind.Speed, -10)),
            Trait("patchwork", new TraitEffect(TraitEffectKind.ChassisStat, -5, ChassisStat.Armor), new TraitEffect(TraitEffectKind.ChassisStat, -20, ChassisStat.Health))
        ];

        TraitRules.Factor(traits, TraitEffectKind.ChassisStat, ChassisStat.Armor).Should().BeApproximately(1.1, 1e-9);
        TraitRules.Factor(traits, TraitEffectKind.ChassisStat, ChassisStat.Health).Should().BeApproximately(0.8, 1e-9);
        TraitRules.Factor(traits, TraitEffectKind.ChassisStat, ChassisStat.Shield).Should().Be(1);
        TraitRules.Factor(traits, TraitEffectKind.Speed).Should().BeApproximately(0.9, 1e-9);
        TraitRules.Added([..traits, Trait("bolted", new TraitEffect(TraitEffectKind.ChassisStat, 40, ChassisStat.Armor, Added: true))], TraitEffectKind.ChassisStat, ChassisStat.Armor)
            .Should().Be(40);
        TraitRules.Factor([Trait("bolted", new TraitEffect(TraitEffectKind.ChassisStat, 40, ChassisStat.Armor, Added: true))], TraitEffectKind.ChassisStat, ChassisStat.Armor)
            .Should().Be(1);
        TraitRules.Factor([Trait("ruin", new TraitEffect(TraitEffectKind.Speed, -95))], TraitEffectKind.Speed).Should().Be(TraitRules.MinFactor);
    }

    [Test]
    public void Magazine_ScalesThenAddsAndKeepsARound()
    {
        var drum = Trait("drum", new TraitEffect(TraitEffectKind.Magazine, 30), new TraitEffect(TraitEffectKind.Magazine, 4, Added: true));
        var trimmed = Trait("trimmed", new TraitEffect(TraitEffectKind.Magazine, -5), new TraitEffect(TraitEffectKind.Magazine, -2, Added: true));

        TraitRules.Magazine([drum], 10).Should().Be(17);
        TraitRules.Magazine([drum, trimmed], 10).Should().Be(15);
        TraitRules.Magazine([Trait("stub", new TraitEffect(TraitEffectKind.Magazine, -99))], 50).Should().Be(5);
        TraitRules.Magazine([trimmed], 2).Should().Be(1);
    }

    [Test]
    public void VehicleDataTraits_GiveTheUnitItsOwnVehicleData()
    {
        new ChassisChanges([], [], UnitLoadout.Empty, [Trait("cheap", new TraitEffect(TraitEffectKind.Upkeep, -10))]).ChangesVehicleData.Should().BeFalse();
        new ChassisChanges([], [], UnitLoadout.Empty, [Trait("loaders", new TraitEffect(TraitEffectKind.VehicleModifier, 0.1, Modifier: "ReloadSpeed"))])
            .ChangesVehicleData.Should().BeTrue();
    }
}
