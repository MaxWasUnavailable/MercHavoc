using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Items;
using MercHavoc.Core.Traits;
using static MercHavoc.Tests.Scenarios.TestContent;

namespace MercHavoc.Tests.Items;

public class ModuleAbilitiesTests
{
    private static readonly TraitBook NoTraits = TraitBook.Parse([]);

    private static ItemVariant Module(string id, params TraitEffect[] effects) =>
        new ItemVariant(id, Plate, id, [], [], 18000, null) { Effects = effects };

    private static readonly ItemVariant CapacitorBank = Module("bank", new TraitEffect(TraitEffectKind.Recharge, 35), new TraitEffect(TraitEffectKind.RechargeDelay, -50));
    private static readonly ItemVariant FlickerWard = Module("ward", new TraitEffect(TraitEffectKind.ShieldDelay, -65));

    private static ItemVariantBook Parse(string effects) => ItemVariantBook.Parse([("modules.json", $$"""
        { "schemaVersion": 1, "itemVariants": [ { "id": "bank", "item": "{{Plate}}", "name": "Bank", "availability": [], "price": 18000, "effects": [ {{effects}} ] } ] }
        """)]);

    [Test]
    public void Parse_ReadsTheThreeKindsAsPercentages_AndShowsThemAsRows()
    {
        var book = Parse("""{ "kind": "shieldDelay", "percent": -65 }, { "kind": "recharge", "percent": 35 }, { "kind": "rechargeDelay", "percent": -50 }""");

        book.Errors.Should().BeEmpty();
        var bank = book.Checked(Catalog, NoTraits, _ => false).All.Single();
        bank.Rows.Should().Equal(new StatRow("Shield Delay", "-65%", CardKeywords.ShieldDelay, TraitEffectKind.ShieldDelay),
            new StatRow("Recharge", "+35%", CardKeywords.Recharge, TraitEffectKind.Recharge),
            new StatRow("Recharge Delay", "-50%", CardKeywords.RechargeDelay, TraitEffectKind.RechargeDelay));
    }

    [Test]
    public void Parse_RefusesAnAmount_AndTheKindsOnWeaponsAndUnits()
    {
        Parse("""{ "kind": "recharge", "amount": 2 }""").Errors.Should().Contain(error => error.EndsWith("a recharge effect doesn't take 'amount'"));

        var weapon = ItemVariantBook.Parse([("weapons.json", $$"""
            { "schemaVersion": 1, "itemVariants": [ { "id": "gun-x", "item": "{{Gun}}", "name": "Gun X", "availability": [], "price": 900,
              "effects": [ { "kind": "rechargeDelay", "percent": -50 } ] } ] }
            """)]).Checked(Catalog, NoTraits, _ => false);
        weapon.Errors.Should().Equal("Item variant 'gun-x': a weapon variant doesn't take the effect kind 'rechargeDelay'");

        TraitBook.Parse([("units.json", """
            { "schemaVersion": 1, "target": "unit", "traits": [ { "id": "quick", "name": "Quick", "description": "Quick.", "effects": [ { "kind": "shieldDelay", "percent": -20 } ] } ] }
            """)]).Errors.Should().ContainSingle().Which.Should().Contain("doesn't take the effect kind 'shieldDelay'");
    }

    [Test]
    public void Of_AddsUpThePercentagesOfTheFittedModules_NeverBelowATenth()
    {
        ModuleAbilities.Of([]).Should().Be(ModuleAbilities.None);
        ModuleAbilities.Of([Module("plain", new TraitEffect(TraitEffectKind.Strength, 50))]).IsNone.Should().BeTrue();

        ModuleAbilities.Of([CapacitorBank, FlickerWard]).Should().Be(new ModuleAbilities(0.35, 1.35, 0.5));
        ModuleAbilities.Of([CapacitorBank, CapacitorBank, FlickerWard, FlickerWard]).Should().Be(new ModuleAbilities(0.1, 1.7, 0.1));
    }

    [Test]
    public void ShieldDelay_ScalesTheGamesDelay() => ModuleAbilities.Of([FlickerWard]).ShieldDelayOf(3).Should().Be(1.05);

    [Test]
    public void Recharging_RefillsFasterAndSoonerOnAWeaponThatRecharges_AndLeavesAMagazineWeapon()
    {
        var bank = ModuleAbilities.Of([CapacitorBank]);

        bank.Recharging(new WeaponRecharge(true, 2.7, 0.4)).Should().Be(new WeaponRecharge(true, 2, 0.2));
        bank.Recharging(new WeaponRecharge(false, 2.7, 0.5)).Should().Be(new WeaponRecharge(false, 2.7, 0.5));
    }

    [Test]
    public void Recharging_ScalesWhatAnAutoloaderWeaponSpawnsWith()
    {
        // An autoloader's own reload time effect is on its template, so the module's recharge scales the reload time it spawns with.
        var spawned = new WeaponRecharge(true, 1.5 * 1.35, WeaponAutoloader.GameDelay);

        ModuleAbilities.Of([CapacitorBank]).Recharging(spawned).Should().Be(new WeaponRecharge(true, 1.5, 0.25));
    }
}
