using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Traits;
using MercHavoc.Tests.Variants;

namespace MercHavoc.Tests.Traits;

public class TraitBookTests
{
    private static string File(string traits, string target = "unit") => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "target": "{{target}}",
          "traits": [ {{traits}} ]
        }
        """;

    private static string Trait(string id, string effects) =>
        $$"""{ "id": "{{id}}", "name": "Name", "description": "What it is.", "effects": [ {{effects}} ] }""";

    private static TraitBook Parse(string json) => TraitBook.Parse([("units.json", json)]);

    [Test]
    public void Parse_ReadsEveryEffectKind()
    {
        var book = Parse(File(Trait("everything", """
            { "kind": "chassisStat", "stat": "armorRegeneration", "percent": 15 },
            { "kind": "chassisStat", "stat": "Armor", "amount": 40 },
            { "kind": "vehicleModifier", "modifier": "reloadspeed", "amount": 0.1 },
            { "kind": "mountModifier", "modifier": "RecoilModifier", "amount": 0.8, "mounts": [ 0, 2 ] },
            { "kind": "mountModifier", "modifier": "ReloadSpeed", "amount": 0.05 },
            { "kind": "speed", "percent": -10 },
            { "kind": "repairCost", "percent": -20 },
            { "kind": "upkeep", "percent": 25 },
            { "kind": "sectionPassThrough", "percent": 50 }
            """)));

        book.Errors.Should().BeEmpty();
        book.Find("EVERYTHING")!.Effects.Should().BeEquivalentTo([
            new TraitEffect(TraitEffectKind.ChassisStat, 15, ChassisStat.ArmorRegeneration),
            new TraitEffect(TraitEffectKind.ChassisStat, 40, ChassisStat.Armor, Added: true),
            new TraitEffect(TraitEffectKind.VehicleModifier, 0.1, Modifier: "ReloadSpeed"),
            new TraitEffect(TraitEffectKind.MountModifier, 0.8, Modifier: "RecoilModifier", Mounts: [0, 2]),
            new TraitEffect(TraitEffectKind.MountModifier, 0.05, Modifier: "ReloadSpeed"),
            new TraitEffect(TraitEffectKind.Speed, -10),
            new TraitEffect(TraitEffectKind.RepairCost, -20),
            new TraitEffect(TraitEffectKind.Upkeep, 25),
            new TraitEffect(TraitEffectKind.SectionPassThrough, 50)
        ], options => options.WithStrictOrdering());
        book.Find("everything")!.Summary.Should().Be(
            "armor regeneration +15%, armor +40, reload speed +10%, recoil -20% on weapon mounts 1, 3, reload speed +5%, top speed -10%, repair cost -20%, " +
            "upkeep +25%, hits passed from weapon sections to the hull +50%");
    }

    [Test]
    public void Parse_RejectsAnUnknownEffectKind()
    {
        var book = Parse(File(Trait("cloaked", """{ "kind": "invisibility", "percent": 100 }""")));

        book.All.Should().BeEmpty();
        book.Errors.Should().ContainSingle().Which.Should()
            .StartWith("units.json, trait 'cloaked', effect 1: unknown effect kind 'invisibility'; expected chassisStat, ").And.EndWith(", sectionPassThrough");
        TraitBook.Parse([("modules.json", File("""{ "id": "cloaked", "name": "Cloaked", "effects": [ { "kind": "invisibility", "percent": 100 } ] }""", "module"))])
            .Errors.Should().Equal("modules.json, trait 'cloaked', effect 1: unknown effect kind 'invisibility'; expected strength, weight");
    }

    [Test]
    public void EveryEffectKind_AppliesToATarget() =>
        Enum.GetValues<TraitEffectKind>().Should().OnlyContain(kind => Enum.GetValues<TraitTarget>().Any(target => kind.AppliesTo(target)));

    [Test]
    public void Parse_ReadsEveryItemEffectKind()
    {
        var book = TraitBook.Parse([
            ("modules.json", File("""
                { "id": "thick", "name": "Thick", "effects": [ { "kind": "strength", "percent": 20 }, { "kind": "weight", "percent": 10 } ] }
                """, "module")),
            ("weapons.json", File("""
                { "id": "everything", "name": "Everything", "effects": [
                  { "kind": "reloadTime", "percent": -15 }, { "kind": "magazine", "percent": 20, "amount": -2 }, { "kind": "magazine", "amount": 5 },
                  { "kind": "fireRate", "percent": 10 }, { "kind": "spread", "percent": -25 }, { "kind": "recoil", "percent": 12.5 }, { "kind": "damage", "percent": 25 },
                  { "kind": "jam", "percent": 2.5 }, { "kind": "overheat", "shots": 40, "coolSeconds": 4.5 }
                ] }
                """, "weapon"))
        ]);

        book.Errors.Should().BeEmpty();
        book.Find("everything")!.Effects.Should().Equal(
            new TraitEffect(TraitEffectKind.ReloadTime, -15),
            new TraitEffect(TraitEffectKind.Magazine, 20),
            new TraitEffect(TraitEffectKind.Magazine, -2, Added: true),
            new TraitEffect(TraitEffectKind.Magazine, 5, Added: true),
            new TraitEffect(TraitEffectKind.FireRate, 10),
            new TraitEffect(TraitEffectKind.Spread, -25),
            new TraitEffect(TraitEffectKind.Recoil, 12.5),
            new TraitEffect(TraitEffectKind.Damage, 25),
            new TraitEffect(TraitEffectKind.Jam, 2.5),
            new TraitEffect(TraitEffectKind.Overheat, 40, CoolSeconds: 4.5));
        book.Find("everything")!.Summary.Should().Be(
            "Reload time -15%, magazine +20%, magazine -2, magazine +5, fire rate +10%, spread -25%, recoil +12.5%, damage +25%, jams 2.5%, overheats after 40 shots");
        book.Find("thick")!.Summary.Should().Be("Strength +20%, weight +10%");
    }

    [Test]
    public void Parse_RejectsMalformedItemEffects()
    {
        var book = TraitBook.Parse([("weapons.json", File("""
            { "id": "bad", "name": "Bad", "effects": [
              { "kind": "magazine" }, { "kind": "magazine", "percent": -100, "amount": 5 }, { "kind": "magazine", "amount": 2.5 }, { "kind": "spread", "amount": 2, "percent": 5 },
              { "kind": "recoil", "percent": NaN }, { "kind": "recoil", "percent": 1e308 }, { "kind": "magazine", "amount": -1e30 }, { "kind": "magazine", "amount": Infinity },
              { "kind": "jam", "percent": -5 }, { "kind": "jam", "percent": 101 }, { "kind": "spread", "percent": 5, "shots": 40 },
              { "kind": "overheat", "shots": 0.5, "coolSeconds": 4 }, { "kind": "overheat", "shots": 40 }, { "kind": "overheat", "percent": 5, "shots": 40, "coolSeconds": NaN }
            ] }
            """, "weapon"))]);

        book.All.Should().BeEmpty();
        book.Errors.Should().Equal(
            "weapons.json, trait 'bad', effect 1: the percent must be other than 0, above -100 and at most 9900",
            "weapons.json, trait 'bad', effect 2: the percent must be other than 0, above -100 and at most 9900",
            "weapons.json, trait 'bad', effect 3: the amount must be a whole number of rounds other than 0, at most 10000 either way",
            "weapons.json, trait 'bad', effect 4: a spread effect doesn't take 'amount'",
            "weapons.json, trait 'bad', effect 5: the percent must be other than 0, above -100 and at most 9900",
            "weapons.json, trait 'bad', effect 6: the percent must be other than 0, above -100 and at most 9900",
            "weapons.json, trait 'bad', effect 7: the amount must be a whole number of rounds other than 0, at most 10000 either way",
            "weapons.json, trait 'bad', effect 8: the amount must be a whole number of rounds other than 0, at most 10000 either way",
            "weapons.json, trait 'bad', effect 9: the percent must be above 0 and at most 100",
            "weapons.json, trait 'bad', effect 10: the percent must be above 0 and at most 100",
            "weapons.json, trait 'bad', effect 11: a spread effect doesn't take 'shots'",
            "weapons.json, trait 'bad', effect 12: the shots (whole) and the coolSeconds must be above 0 and at most 10000",
            "weapons.json, trait 'bad', effect 13: the shots (whole) and the coolSeconds must be above 0 and at most 10000",
            "weapons.json, trait 'bad', effect 14: an overheat effect doesn't take 'percent'",
            "weapons.json, trait 'bad', effect 14: the shots (whole) and the coolSeconds must be above 0 and at most 10000");
    }

    [Test]
    public void Parse_LeavesOutMalformedTraits()
    {
        var book = Parse(File(string.Join(",",
            Trait("fine", """{ "kind": "speed", "percent": 5 }"""),
            """{ "id": "Bad Id", "effects": [] }""",
            Trait("mixed", """
                { "kind": "speed", "stat": "armor", "percent": 5 }, { "kind": "chassisStat", "stat": "speed", "percent": 5 },
                { "kind": "chassisStat", "stat": "armor", "percent": 5, "amount": 10 }, { "kind": "speed", "amount": 10 }
                """),
            Trait("modifiers", """
                { "kind": "vehicleModifier", "modifier": "AblativeArmor", "amount": 1 },
                { "kind": "mountModifier", "modifier": "ReloadSpeed", "percent": 10, "mounts": [ 1, 1 ] },
                { "kind": "mountModifier", "modifier": "RecoilModifier", "amount": -0.5 }
                """),
            Trait("unbounded", """
                { "kind": "chassisStat", "stat": "armor", "amount": NaN }, { "kind": "chassisStat", "stat": "armor", "amount": -1e30 },
                { "kind": "vehicleModifier", "modifier": "RadarRange", "amount": Infinity }, { "kind": "mountModifier", "modifier": "ReloadSpeed", "amount": NaN }
                """),
            Trait("wrecked", """{ "kind": "upkeep", "percent": -100 }"""),
            Trait("fine", """{ "kind": "speed", "percent": 10 }"""))));

        book.All.Select(t => t.Id).Should().Equal("fine");
        book.Find("fine")!.Effects.Single().Amount.Should().Be(5);
        book.Errors.Should().BeEquivalentTo(
            "units.json, trait 'Bad Id': the id must be lowercase letters and digits separated by single '-'",
            "units.json, trait 'Bad Id': the name is missing",
            "units.json, trait 'Bad Id': the description is missing",
            "units.json, trait 'Bad Id': it has no effects",
            "units.json, trait 'mixed', effect 1: a speed effect doesn't take 'stat'",
            "units.json, trait 'mixed', effect 2: 'speed' isn't a chassis stat; expected health, armor, shield, healthRegeneration, armorRegeneration, shieldRegeneration",
            "units.json, trait 'mixed', effect 3: a chassis stat effect takes either a percent or an amount, other than 0 and at most 10000 either way",
            "units.json, trait 'mixed', effect 4: a speed effect doesn't take 'amount'",
            "units.json, trait 'mixed', effect 4: the percent must be other than 0, above -100 and at most 9900",
            "units.json, trait 'modifiers', effect 1: 'AblativeArmor' isn't a modifier a trait can add; expected ReloadSpeed, RadarRange",
            "units.json, trait 'modifiers', effect 2: a mountModifier effect doesn't take 'percent'",
            "units.json, trait 'modifiers', effect 2: the amount must be other than 0 and at most 10000 either way",
            "units.json, trait 'modifiers', effect 2: the mounts must be distinct weapon mount numbers from 0; leave them out for every mount",
            "units.json, trait 'modifiers', effect 3: a recoil amount multiplies the recoil and must be above 0",
            "units.json, trait 'unbounded', effect 1: a chassis stat effect takes either a percent or an amount, other than 0 and at most 10000 either way",
            "units.json, trait 'unbounded', effect 2: a chassis stat effect takes either a percent or an amount, other than 0 and at most 10000 either way",
            "units.json, trait 'unbounded', effect 3: the amount must be other than 0 and at most 10000 either way",
            "units.json, trait 'unbounded', effect 4: the amount must be other than 0 and at most 10000 either way",
            "units.json, trait 'wrecked', effect 1: the percent must be other than 0, above -100 and at most 9900",
            "units.json, trait 'fine': the id is used by another trait in units.json");
    }

    [Test]
    public void Parse_ReportsAMalformedFileInsteadOfThrowing()
    {
        Parse("""{ "schemaVersion": 1, "traits": """).Errors.Should().ContainSingle().Which.Should().StartWith("units.json: invalid trait file:");
        Parse("""{ "schemaVersion": 2, "target": "unit", "traits": [] }""").Errors.Should().Equal("units.json: unsupported trait file schemaVersion 2; expected 1");
        Parse("""{ "schemaVersion": 1, "traits": [] }""").Errors.Should().Equal("units.json: the target is missing; expected unit, weapon, module");
        Parse(File("", "hull")).Errors.Should().Equal("units.json: unknown target 'hull'; expected unit, weapon, module");
    }

    [Test]
    public void Parse_ReadsEveryFileAndUsesAnIdOnceAcrossThem()
    {
        var book = TraitBook.Parse([
            ("more.json", File(Trait("tuned", """{ "kind": "speed", "percent": 5 }"""))),
            ("units.json", File(Trait("tuned", """{ "kind": "speed", "percent": 10 }""") + "," + Trait("sluggish", """{ "kind": "speed", "percent": -5 }"""))),
            ("weapons.json", File("", "Weapon"))
        ]);

        book.All.Select(trait => (trait.Id, trait.Target)).Should().Equal(("tuned", TraitTarget.Unit), ("sluggish", TraitTarget.Unit));
        book.Find("tuned")!.Effects.Single().Amount.Should().Be(5);
        book.Errors.Should().Equal("units.json, trait 'tuned': the id is used by another trait in more.json");
    }

    [Test]
    public void Parse_RejectsAnItemTraitWithAUnitEffectKindOrADescription()
    {
        var book = TraitBook.Parse([
            ("weapons.json", File("""{ "id": "swift", "name": "Swift", "effects": [ { "kind": "speed", "percent": 5 } ] }""", "weapon")),
            ("modules.json", File(Trait("plated", """{ "kind": "chassisStat", "stat": "armor", "percent": 5 }"""), "module"))
        ]);

        book.All.Should().BeEmpty();
        book.Errors.Should().Equal(
            "weapons.json, trait 'swift', effect 1: a weapon trait doesn't take the effect kind 'speed'",
            "modules.json, trait 'plated': a module trait doesn't take a description",
            "modules.json, trait 'plated', effect 1: a module trait doesn't take the effect kind 'chassisStat'");
    }

    [Test]
    public void ShippedTraits_ParseAndCoverEveryShippedVariantsTraits()
    {
        var files = Directory.GetFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "traits"), "*.json")
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(path => (Source: Path.GetFileName(path), Json: System.IO.File.ReadAllText(path)))
            .ToList();

        var book = TraitBook.Parse(files);

        files.Select(file => file.Source).Should().Equal("modules.json", "units.json", "weapons.json");
        book.Errors.Should().BeEmpty();
        VariantFixtures.ShippedBook().All.SelectMany(variant => variant.Traits).Should().NotBeEmpty()
            .And.OnlyContain(id => book.Find(id) != null && book.Find(id)!.Target == TraitTarget.Unit);
    }
}
