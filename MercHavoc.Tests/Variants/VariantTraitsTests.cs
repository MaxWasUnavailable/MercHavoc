using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Tests.Economy;
using Newtonsoft.Json;
using static MercHavoc.Tests.Scenarios.TestContent;

namespace MercHavoc.Tests.Variants;

public class VariantTraitsTests
{
    private static readonly TraitBook Traits = TraitBook.Parse([("units.json", """
        { "schemaVersion": 1, "target": "unit", "traits": [
          { "id": "heavy-plating", "name": "Heavy plating", "description": "Extra armour plates.",
            "effects": [ { "kind": "chassisStat", "stat": "armor", "percent": 15 }, { "kind": "speed", "percent": -10 } ] },
          { "id": "quick-loaders", "name": "Quick loaders", "description": "Faster autoloaders.",
            "effects": [ { "kind": "vehicleModifier", "modifier": "ReloadSpeed", "amount": 0.1 } ] },
          { "id": "steady-third", "name": "Steady third mount", "description": "A braced third mount.",
            "effects": [ { "kind": "mountModifier", "modifier": "RecoilModifier", "amount": 0.5, "mounts": [ 2 ] } ] }
        ] }
        """)]);

    private static Variant Parse(string traits)
    {
        var file = VariantFile.Parse($$"""
            { "schemaVersion": 1, "chassis": "{{Mech}}", "variants": [ { "id": "mech-x", "designation": "Mech X", "availability": [ "market" ], "traits": {{traits}} } ] }
            """, "mech.json");
        file.Errors.Should().BeEmpty();
        return file.Variants.Single();
    }

    [Test]
    public void Checked_GivesTheUnitChangesTheVariantsTraits()
    {
        var variant = Parse("""[ "heavy-plating", "QUICK-LOADERS" ]""").Checked(Catalog, Traits, out var problems);

        problems.Should().BeEmpty();
        variant!.Changes.Traits.Should().Equal(Traits.Find("heavy-plating")!, Traits.Find("quick-loaders")!);
        variant.Changes.ChangesVehicleData.Should().BeTrue();
    }

    [Test]
    public void Checked_FailsAVariantNamingAnUnknownTraitOrMountTheChassisLacks()
    {
        Parse("""[ "heavy-plating", "gold-plating", "steady-third" ]""").Checked(Catalog, Traits, out var problems).Should().BeNull();

        problems.Should().BeEquivalentTo(
            "Variant 'mech-x': unknown trait 'gold-plating'",
            "Variant 'mech-x': trait 'steady-third' changes weapon mount 2, which the chassis doesn't have; it has 2");
    }

    [Test]
    public void Checked_FailsAVariantNamingAWeaponTrait()
    {
        var traits = TraitBook.Parse([("weapons.json", """
            { "schemaVersion": 1, "target": "weapon", "traits": [ { "id": "long-barrel", "name": "Long barrel", "effects": [ { "kind": "spread", "percent": -20 } ] } ] }
            """)]);

        Parse("""[ "long-barrel" ]""").Checked(Catalog, traits, out var problems).Should().BeNull();

        problems.Should().Equal("Variant 'mech-x': trait 'long-barrel' is a weapon trait; a chassis variant takes unit traits");
    }

    [Test]
    public void Parse_ReportsRepeatedTraits()
    {
        VariantFile.Parse($$"""
            { "schemaVersion": 1, "chassis": "{{Mech}}", "variants": [ { "id": "mech-x", "designation": "Mech X", "availability": [ "market" ], "traits": [ "a", "A", "" ] } ] }
            """, "mech.json").Errors.Should().BeEquivalentTo(
            "mech.json, variant 'mech-x': a trait id is blank",
            "mech.json, variant 'mech-x': trait 'a' is listed more than once");
    }

    [Test]
    public void AUnitBoughtAsTheVariant_KeepsItsTraitsInTheSave()
    {
        var variant = Parse("""[ "heavy-plating" ]""").Checked(Catalog, Traits, out _)!;
        var market = new Market([new PriceBasis(Mech, "Mech", ContentKind.Vehicle, [[new ResourceAmount("Salvage", 100)]])],
            new PricingRules(new Dictionary<string, int> { ["Salvage"] = 10 }, new Dictionary<ContentKind, double> { [ContentKind.Vehicle] = 1 }, 50, 0.5,
                new Dictionary<string, int>()), [variant], stock: StockFixtures.Rules(basics: ["variant:mech-x"]));
        var company = Company.Found(new StartingScenario("broke", "Broke", "", 50000, [], []), BaseFixtures.Catalog);

        var unit = market.BuyVariant(company, "mech-x");
        var read = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), BaseFixtures.Catalog).Company!;

        unit.Changes.Traits.Should().Equal(Traits.Find("heavy-plating")!);
        read.Units.Single().Changes.Traits.Should().BeEquivalentTo(unit.Changes.Traits);
        read.Units.Single().Changes.Traits[0].Effects[0].Stat.Should().Be(ChassisStat.Armor);
    }
}
