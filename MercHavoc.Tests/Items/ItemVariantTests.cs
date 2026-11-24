using System;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Derived;
using MercHavoc.Core.Items;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Variants;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Variants;
using static MercHavoc.Tests.Scenarios.TestContent;

namespace MercHavoc.Tests.Items;

public class ItemVariantTests
{
    private static readonly TraitBook Traits = TraitBook.Parse([
        ("modules.json", """
            { "schemaVersion": 1, "target": "module", "traits": [
              { "id": "thick", "name": "Thick", "effects": [ { "kind": "strength", "percent": 20 }, { "kind": "weight", "percent": 10 } ] }
            ] }
            """),
        ("weapons.json", """
            { "schemaVersion": 1, "target": "weapon", "traits": [
              { "id": "long-barrel", "name": "Long Barrel", "effects": [ { "kind": "spread", "percent": -20 } ] },
              { "id": "worn", "name": "Worn", "effects": [ { "kind": "reloadTime", "percent": 15 } ] }
            ] }
            """)
    ]);

    private static string Entry(string id = "gun-long", string item = Gun, string name = "Gun Long", string traits = "\"long-barrel\"",
        string price = ", \"priceFactor\": 1.15", string availability = "[ \"market\" ]", string more = "") => $$"""
        { "id": "{{id}}", "item": "{{item}}", "name": "{{name}}", "traits": [ {{traits}} ], "availability": {{availability}}{{price}}{{more}} }
        """;

    private static (string, string) File(string source, params string[] entries) => (source, $$"""
        // Comments are allowed.
        { "schemaVersion": 1, "itemVariants": [ {{string.Join(", ", entries)}} ] }
        """);

    private static ItemVariantBook Parse(params string[] entries) => ItemVariantBook.Parse([File("weapons.json", entries)]);

    private static ItemVariantBook Check(params string[] entries)
    {
        var book = Parse(entries);
        book.Errors.Should().BeEmpty();
        return book.Checked(Catalog, Traits, item => item == Railgun);
    }

    private static Variant ChassisVariant(string weapons) => VariantFile.Parse($$"""
        { "schemaVersion": 1, "chassis": "{{Mech}}", "variants": [ { "id": "mech-x", "designation": "Mech X", "availability": [ "market" ], "weapons": [ {{weapons}} ] } ] }
        """, "mech.json").Variants.Single();

    [Test]
    public void Parse_ReadsEveryFile()
    {
        var book = ItemVariantBook.Parse([
            File("modules.json", Entry("plate-thick", Plate, "Plate Thick", "\"thick\"", ", \"price\": 900", "[]")),
            File("weapons.json", Entry(traits: "\"long-barrel\", \"worn\""))
        ]);

        book.Errors.Should().BeEmpty();
        book.All.Should().BeEquivalentTo([
            new ItemVariant("plate-thick", Plate, "Plate Thick", ["thick"], [], 900, null),
            new ItemVariant("gun-long", Gun, "Gun Long", ["long-barrel", "worn"], [ItemVariantAvailability.Market], null, 1.15)
        ], options => options.WithStrictOrdering());
        book.Find("ITEM:gun-long")!.AppearsIn(ItemVariantAvailability.Market).Should().BeTrue();
        book.Find("item:plate-thick")!.AppearsIn(ItemVariantAvailability.Market).Should().BeFalse();
    }

    [TestCase("")]
    [TestCase(", \"price\": 900, \"priceFactor\": 1.15")]
    [TestCase(", \"price\": 0")]
    [TestCase(", \"priceFactor\": 0")]
    [TestCase(", \"priceFactor\": NaN")]
    [TestCase(", \"priceFactor\": Infinity")]
    [TestCase(", \"priceFactor\": 1e308")]
    public void Parse_TakesEitherAPriceOrAFactor(string price)
    {
        var book = Parse(Entry(price: price));

        book.All.Should().BeEmpty();
        book.Errors.Should().Equal("weapons.json, item variant 'gun-long': it needs either a price above 0 or a priceFactor above 0, at most 100");
    }

    [Test]
    public void Parse_LeavesOutMalformedItemVariants()
    {
        var book = Parse(
            Entry(),
            Entry("Bad Id", "", "", "\"a\", \"A\", \"\"", availability: "[ \"scenarios\" ]"),
            Entry("gun-longer", "Item:gun-long", "Gun Longer"),
            Entry("gun-plain", name: "Gun Plain", traits: ""),
            """{ "id": "gun-nowhere", "item": "gun-guid", "name": "Gun Nowhere", "traits": [ "worn" ], "price": 5 }""");

        book.All.Select(variant => variant.Id).Should().Equal("gun-long");
        book.Errors.Should().BeEquivalentTo(
            "weapons.json, item variant 'Bad Id': the id must be lowercase letters and digits separated by single '-'",
            "weapons.json, item variant 'Bad Id': the item is missing",
            "weapons.json, item variant 'Bad Id': the name is missing",
            "weapons.json, item variant 'Bad Id': a trait id is blank",
            "weapons.json, item variant 'Bad Id': trait 'a' is listed more than once",
            "weapons.json, item variant 'Bad Id': availability 'scenarios' isn't a place; expected market",
            "weapons.json, item variant 'gun-longer': 'Item:gun-long' is an item variant; the base must be a stock item",
            "weapons.json, item variant 'gun-plain': it has no effects, traits, jam or heat",
            "weapons.json, item variant 'gun-nowhere': the availability is missing; list market or nothing");
    }

    [Test]
    public void Parse_ReadsJamAndHeat_WithOrWithoutTraits()
    {
        var book = Parse(
            Entry(traits: "", more: """, "jam": { "chancePercent": 2, "clearSeconds": 1.5 }"""),
            Entry("gun-hot", name: "Gun Hot", more: """, "heat": { "perShot": 2, "coolPerSecond": 25 }"""),
            $$"""{ "id": "gun-both", "item": "{{Gun}}", "name": "Gun Both", "price": 5, "availability": [], "jam": { "chancePercent": 0.5, "clearSeconds": 3 }, "heat": { "perShot": 100, "coolPerSecond": 0.01 } }""",
            Entry("gun-sound", name: "Gun Sound"));

        book.Errors.Should().BeEmpty();
        book.All.Select(variant => variant.Faults).Should().Equal(
            new WeaponFaults(new WeaponJam(2, 1.5), null),
            new WeaponFaults(null, new WeaponHeat(2, 25)),
            new WeaponFaults(new WeaponJam(0.5, 3), new WeaponHeat(100, 0.01)),
            WeaponFaults.None);
    }

    [Test]
    public void Parse_ReadsEffects_WithOrWithoutTraits()
    {
        var book = Parse(
            Entry(traits: "", more: """, "effects": [ { "kind": "damage", "percent": -40 }, { "kind": "magazine", "percent": 50, "amount": 1 } ]"""),
            Entry("gun-hot", name: "Gun Hot", more: """, "effects": [ { "kind": "fireRate", "percent": 35 } ], "heat": { "perShot": 2, "coolPerSecond": 25 }"""),
            Entry("plate-light", Plate, "Plate Light", "", more: """, "effects": [ { "kind": "strength", "percent": -30 }, { "kind": "weight", "percent": -60 } ]"""));

        book.Errors.Should().BeEmpty();
        book.All.SelectMany(variant => variant.Effects).Should().Equal(
            new TraitEffect(TraitEffectKind.Damage, -40),
            new TraitEffect(TraitEffectKind.Magazine, 50),
            new TraitEffect(TraitEffectKind.Magazine, 1, Added: true),
            new TraitEffect(TraitEffectKind.FireRate, 35),
            new TraitEffect(TraitEffectKind.Strength, -30),
            new TraitEffect(TraitEffectKind.Weight, -60));
    }

    [Test]
    public void Parse_LeavesOutAnItemVariantWithAMalformedEffect()
    {
        var book = Parse(Entry(more: """
            , "effects": [ { "kind": "speed", "percent": 5 }, { "kind": "range", "percent": 5 }, { "kind": "damage", "percent": -100 }, null, { "kind": "recoil", "amount": 2, "percent": 5 } ]
            """));

        book.All.Should().BeEmpty();
        book.Errors.Should().Equal(
            "weapons.json, item variant 'gun-long', effect 1: an item variant doesn't take the effect kind 'speed'",
            "weapons.json, item variant 'gun-long', effect 2: unknown effect kind 'range'; expected damage, fireRate, magazine, reloadTime, spread, recoil, strength, weight",
            "weapons.json, item variant 'gun-long', effect 3: the percent must be other than 0, above -100 and at most 9900",
            "weapons.json, item variant 'gun-long', effect 4: the kind is missing; expected damage, fireRate, magazine, reloadTime, spread, recoil, strength, weight",
            "weapons.json, item variant 'gun-long', effect 5: a recoil effect doesn't take 'amount'");
    }

    [TestCase("""{ "clearSeconds": 1 }""", null, "the jam's chancePercent must be above 0 and at most 100")]
    [TestCase("""{ "chancePercent": 101, "clearSeconds": 1 }""", null, "the jam's chancePercent must be above 0 and at most 100")]
    [TestCase("""{ "chancePercent": 2 }""", null, "the jam's clearSeconds must be above 0 and at most 10000")]
    [TestCase("""{ "chancePercent": 2, "clearSeconds": NaN }""", null, "the jam's clearSeconds must be above 0 and at most 10000")]
    [TestCase(null, """{ "coolPerSecond": 25 }""", "the heat's perShot must be at least 0.01 and at most 100")]
    [TestCase(null, """{ "perShot": 101, "coolPerSecond": 25 }""", "the heat's perShot must be at least 0.01 and at most 100")]
    [TestCase(null, """{ "perShot": 2 }""", "the heat's coolPerSecond must be at least 0.01 and at most 10000")]
    [TestCase(null, """{ "perShot": 2, "coolPerSecond": 0 }""", "the heat's coolPerSecond must be at least 0.01 and at most 10000")]
    public void Parse_LeavesOutAJamOrHeatOutOfBounds(string? jam, string? heat, string error)
    {
        var book = Parse(Entry(more: $", \"jam\": {jam ?? "null"}, \"heat\": {heat ?? "null"}"));

        book.All.Should().BeEmpty();
        book.Errors.Should().Equal($"weapons.json, item variant 'gun-long': {error}");
    }

    [Test]
    public void Rows_ShowTheEffectsInOrderThenTheTraitsTheJamAndTheHeat()
    {
        var book = Check(Entry(traits: "\"long-barrel\", \"worn\"",
            more: """
                , "effects": [
                  { "kind": "recoil", "percent": 50 }, { "kind": "reloadTime", "percent": 120 }, { "kind": "magazine", "percent": 100, "amount": -2 },
                  { "kind": "spread", "percent": 12.5 }, { "kind": "damage", "percent": -40 }, { "kind": "fireRate", "percent": 35 }
                ], "jam": { "chancePercent": 2, "clearSeconds": 1.5 }, "heat": { "perShot": 2, "coolPerSecond": 25 }
                """));

        book.All.Single().Rows.Should().Equal(
            ("Damage", "-40%"), ("Fire rate", "+35%"), ("Magazine", "+100%, -2"), ("Reload time", "+120%"), ("Spread", "+12.5%"), ("Recoil", "+50%"),
            ("Long Barrel", "Spread -20%"), ("Worn", "Reload time +15%"), ("Jams", "2%"), ("Overheats", "after 50 shots"));
    }

    [Test]
    public void Parse_UsesAnIdAndANameOnceAcrossTheFiles()
    {
        var book = ItemVariantBook.Parse([
            File("a.json", Entry()),
            File("b.json", Entry(name: "Gun Other"), Entry("gun-copy", name: " gun long "))
        ]);

        book.All.Select(variant => variant.Name).Should().Equal("Gun Long");
        book.Errors.Should().Equal(
            "b.json, item variant 'gun-long': the id is used by another item variant in a.json",
            "b.json, item variant 'gun-copy': the name 'gun long' is used by item variant 'gun-long' in a.json");
    }

    [Test]
    public void Parse_TakesAPriceFactorUpToTheLimit() => Parse(Entry(price: ", \"priceFactor\": 100")).All.Single().PriceFactor.Should().Be(100);

    [Test]
    public void Parse_TrimsTheName() => Parse(Entry(name: " Gun Long ")).All.Single().Name.Should().Be("Gun Long");

    [Test]
    public void Parse_ReportsAMalformedFileInsteadOfThrowing()
    {
        static string Error(string json) => ItemVariantBook.Parse([("weapons.json", json)]).Errors.Should().ContainSingle().Subject;

        Error("").Should().Be("weapons.json: invalid item variant file: it is empty");
        Error("""{ "schemaVersion": 1, "variants": [] }""").Should().StartWith("weapons.json: invalid item variant file:");
        Error("""{ "schemaVersion": 2 }""").Should().Be("weapons.json: unsupported item variant file schemaVersion 2; expected 1");
    }

    [Test]
    public void Checked_ResolvesTheTraitsAndSpellsTheBaseAsTheGameDoes()
    {
        var book = Check(Entry(item: "GUN-guid", traits: "\"long-barrel\", \"WORN\""), Entry("plate-thick", Plate, "Plate Thick", "\"thick\""));

        book.Errors.Should().BeEmpty();
        book.All.Select(variant => variant.Item).Should().Equal(Gun, Plate);
        book.Find("item:gun-long")!.Traits.Should().Equal(Traits.Find("long-barrel")!, Traits.Find("worn")!);
    }

    [Test]
    public void AllEffects_CombineTheItemVariantsOwnWithItsTraits()
    {
        var variant = Check(Entry(traits: "\"long-barrel\", \"worn\"",
            more: """, "effects": [ { "kind": "reloadTime", "percent": 35 }, { "kind": "damage", "percent": 25 } ]""")).All.Single();

        TraitRules.Factor(variant.AllEffects, TraitEffectKind.ReloadTime).Should().BeApproximately(1.5, 1e-9);
        TraitRules.Factor(variant.AllEffects, TraitEffectKind.Damage).Should().BeApproximately(1.25, 1e-9);
        TraitRules.Factor(variant.AllEffects, TraitEffectKind.Spread).Should().BeApproximately(0.8, 1e-9);
    }

    [Test]
    public void Checked_LeavesOutAnUnfitBaseOrAnotherTargetsTraitOrEffect()
    {
        var book = Check(
            Entry("ghost", "no-such-gun", "Ghost"),
            Entry("mech-long", Mech, "Mech Long"),
            Entry("railgun-long", "RAILGUN-guid", "Railgun Long"),
            Entry("gun-thick", name: "Gun Thick", traits: "\"thick\""),
            Entry("plate-long", Plate, "Plate Long"),
            Entry("gun-gold", name: "Gun Gold", traits: "\"gold\", \"worn\""),
            Entry("gun-light", name: "Gun Light", more: """, "effects": [ { "kind": "damage", "percent": 5 }, { "kind": "weight", "percent": -5 } ]"""),
            Entry("plate-sharp", Plate, "Plate Sharp", "", more: """, "effects": [ { "kind": "damage", "percent": 5 } ]"""),
            Entry("plate-jam", Plate, "Plate Jam", "\"thick\"", more: """, "jam": { "chancePercent": 2, "clearSeconds": 1.5 }"""));

        book.All.Should().BeEmpty();
        book.Errors.Should().Equal(
            "Item variant 'ghost': unknown item 'no-such-gun'",
            "Item variant 'mech-long': 'mech-guid' is not a weapon or module",
            "Item variant 'railgun-long': 'railgun-guid' is a support item",
            "Item variant 'gun-thick': trait 'thick' is a module trait; a weapon variant takes weapon traits",
            "Item variant 'plate-long': trait 'long-barrel' is a weapon trait; a module variant takes module traits",
            "Item variant 'gun-gold': unknown trait 'gold'",
            "Item variant 'gun-light': a weapon variant doesn't take the effect kind 'weight'",
            "Item variant 'plate-sharp': a module variant doesn't take the effect kind 'damage'",
            "Item variant 'plate-jam': a module variant doesn't take jam or heat");
    }

    [Test]
    public void Catalog_HoldsAnItemVariantAsItsBaseItem()
    {
        var content = Catalog.With(Check(Entry(), Entry("bulkhead-thick", Bulkhead, "Bulkhead Thick", "\"thick\"")).All);

        content.TryGet("item:gun-long", out var gun).Should().BeTrue();
        gun.Should().Be(new ContentItem("item:gun-long", ContentKind.Equipment, "Ballistic", "Portable", Base: Gun));
        content.TryGet("item:bulkhead-thick", out var bulkhead).Should().BeTrue();
        bulkhead.Should().Be(new ContentItem("item:bulkhead-thick", ContentKind.Module, "Armor", SlotCost: 2, Base: Bulkhead));
        content.MountModifierTypes.Should().BeEquivalentTo(Catalog.MountModifierTypes);
    }

    [Test]
    public void AChassisVariant_FitsAnItemVariantWhereItsBaseFits_AndIsntPlain()
    {
        var content = Catalog.With(Check(Entry(), Entry("cannon-long", Cannon, "Cannon Long")).All);

        var variant = ChassisVariant("""{ "mount": 0, "item": "ITEM:gun-long" }, { "mount": 1, "item": "item:cannon-long" }""").Checked(content, Traits, out _)!;
        ChassisVariant("""{ "mount": 0, "item": "item:cannon-long" }""").Checked(content, Traits, out var problems).Should().BeNull();

        variant.Loadout.Items.Should().Equal("item:gun-long", "item:cannon-long");
        variant.IsPlain.Should().BeFalse();
        ChassisVariant($$"""{ "mount": 0, "item": "{{Gun}}" }""").IsPlain.Should().BeTrue();
        problems.Should().Equal("Variant 'mech-x': weapon mount 0 takes Portable items, not 'item:cannon-long' (Light)");
    }

    [Test]
    public void StockBuild_FitsBaseItemsOnly()
    {
        var content = Catalog.With(Check(Entry(), Entry("plate-thick", Plate, "Plate Thick", "\"thick\"")).All);
        var items = content.Items.Where(item => item.Kind != ContentKind.Vehicle).Select(item => new StockItem(item, item.Base != null ? 1 : 100));

        StockBuild.Generate(MechMounts, items).Items.Should().Equal(Gun, Cannon, Bulkhead, Frame);
    }

    [Test]
    public void Scenarios_DontTakeItemVariants()
    {
        var content = Catalog.With(Check(Entry()).All);
        var scenario = ScenarioFile.Parse($$"""
            { "schemaVersion": 1, "scenarios": [ {
              "id": "broke", "name": "Broke", "blurb": "Broke.", "startingFunds": 1500,
              "units": [ { "name": "Creaker", "chassis": "{{Mech}}", "condition": 1, "weapons": [ { "mount": 0, "item": "item:gun-long" } ] } ],
              "gear": [ { "item": "item:gun-long", "count": 1 } ]
            } ] }
            """).Scenarios.Single();

        scenario.Validate(content).Should().Equal(
            "Scenario 'broke', unit 'Creaker': 'item:gun-long' is an item variant; a scenario can't name item variants",
            "Scenario 'broke', gear: 'item:gun-long' is an item variant; a scenario can't name item variants");
    }

    [Test]
    public void ShippedItemVariants_ParseAndShareShippedTraits()
    {
        var files = ItemVariantFixtures.ShippedFiles("item-variants");
        var traits = TraitBook.Parse(ItemVariantFixtures.ShippedFiles("traits"));
        var book = ItemVariantBook.Parse(files);

        files.Select(file => file.Source).Should().Equal("modules.json", "weapons.json");
        book.Errors.Should().BeEmpty();
        book.All.Should().NotBeEmpty();
        var users = book.All.SelectMany(itemVariant => itemVariant.TraitIds).ToLookup(id => id, StringComparer.OrdinalIgnoreCase);
        users.Select(user => traits.Find(user.Key)?.Target).Should().NotContain([null, TraitTarget.Unit]);
        traits.All.Where(trait => trait.Target != TraitTarget.Unit).Should().OnlyContain(trait => users[trait.Id].Count() > 1);
    }

    [Test]
    public void ShippedWreckOnlyItemVariants_AreFittedOnlyToFieldedUnitsTheMarketDoesntSell()
    {
        var wreckOnly = ItemVariantBook.Parse(ItemVariantFixtures.ShippedFiles("item-variants")).All
            .Where(item => !item.AppearsIn(ItemVariantAvailability.Market))
            .Select(item => item.Key)
            .ToList();
        var carriers = VariantFixtures.ShippedBook().All
            .SelectMany(unit => unit.Loadout.Items.Distinct(), (unit, item) => (Unit: unit, Item: item))
            .Where(fit => wreckOnly.Contains(fit.Item, StringComparer.OrdinalIgnoreCase))
            .ToList();
        var fielded = FactionFixtures.ShippedFactions().SelectMany(faction => faction.Units).Select(unit => unit.Variant).ToList();

        wreckOnly.Should().BeEquivalentTo("item:amr-big-bore", "item:half-charge", "item:siege-rail", "item:ready-rack", "item:sawn-off");
        carriers.Where(fit => fielded.Contains(fit.Unit.Id)).Select(fit => fit.Item).Distinct().Should().BeEquivalentTo(wreckOnly);
        carriers.Where(fit => fit.Unit.AppearsIn(VariantAvailability.Market)).Select(fit => (fit.Unit.Id, fit.Item))
            .Should().BeEmpty("the market sells a unit with the items it carries");
    }

    [Test]
    public void ShippedVariants_NameShippedItemVariants() =>
        VariantFixtures.ShippedBook().All.SelectMany(unit => unit.Loadout.Items).Where(ItemKey.IsKey)
            .Should().BeSubsetOf(ItemVariantBook.Parse(ItemVariantFixtures.ShippedFiles("item-variants")).All.Select(item => item.Key));
}
