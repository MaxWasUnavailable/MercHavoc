using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Variants;

namespace MercHavoc.Tests.Traits;

public class TraitBookTests
{
    private static string File(string traits) => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "traits": [ {{traits}} ]
        }
        """;

    private static string Trait(string id, string effects) =>
        $$"""{ "id": "{{id}}", "name": "Name", "description": "What it is.", "effects": [ {{effects}} ] }""";

    [Test]
    public void Parse_ReadsEveryEffectKind()
    {
        var book = TraitBook.Parse(File(Trait("everything", """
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
        var book = TraitBook.Parse(File(Trait("cloaked", """{ "kind": "invisibility", "percent": 100 }""")));

        book.All.Should().BeEmpty();
        book.Errors.Should().ContainSingle().Which.Should().StartWith("Trait 'cloaked', effect 1: unknown effect kind 'invisibility'; expected chassisStat, ");
    }

    [Test]
    public void Parse_LeavesOutMalformedTraits()
    {
        var book = TraitBook.Parse(File(string.Join(",",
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
            Trait("wrecked", """{ "kind": "upkeep", "percent": -100 }"""),
            Trait("fine", """{ "kind": "speed", "percent": 10 }"""))));

        book.All.Select(t => t.Id).Should().Equal("fine");
        book.Find("fine")!.Effects.Single().Amount.Should().Be(5);
        book.Errors.Should().BeEquivalentTo(
            "Trait 'Bad Id': the id must be lowercase letters and digits separated by single '-'",
            "Trait 'Bad Id': the name is missing",
            "Trait 'Bad Id': the description is missing",
            "Trait 'Bad Id': it has no effects",
            "Trait 'mixed', effect 1: a speed effect doesn't take 'stat'",
            "Trait 'mixed', effect 2: 'speed' isn't a chassis stat; expected health, armor, shield, healthRegeneration, armorRegeneration, shieldRegeneration",
            "Trait 'mixed', effect 3: a chassis stat effect takes either a percent or an amount other than 0",
            "Trait 'mixed', effect 4: a speed effect doesn't take 'amount'",
            "Trait 'mixed', effect 4: the percent is missing or 0, or isn't above -100",
            "Trait 'modifiers', effect 1: 'AblativeArmor' isn't a modifier a trait can add; expected RearmSpeed, ReloadSpeed, RadarRange",
            "Trait 'modifiers', effect 2: a mountModifier effect doesn't take 'percent'",
            "Trait 'modifiers', effect 2: the amount is missing or 0",
            "Trait 'modifiers', effect 2: the mounts must be distinct weapon mount numbers from 0; leave them out for every mount",
            "Trait 'modifiers', effect 3: a recoil amount multiplies the recoil and must be above 0",
            "Trait 'wrecked', effect 1: the percent is missing or 0, or isn't above -100",
            "Trait 'fine': the id is used more than once");
    }

    [Test]
    public void Parse_ReportsAMalformedFileInsteadOfThrowing()
    {
        TraitBook.Parse("""{ "schemaVersion": 1, "traits": """).Errors.Should().ContainSingle().Which.Should().StartWith("Invalid trait file:");
        TraitBook.Parse("""{ "schemaVersion": 2, "traits": [] }""").Errors.Should().Equal("Unsupported trait file schemaVersion 2; expected 1");
    }

    [Test]
    public void ShippedTraits_ParseAndCoverEveryShippedVariantsTraits()
    {
        var content = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content");
        var book = TraitBook.Parse(System.IO.File.ReadAllText(Path.Combine(content, "traits.json")));
        var variants = VariantBook.Parse(Directory.GetFiles(Path.Combine(content, "variants"), "*.json")
            .Select(path => (Path.GetFileName(path), System.IO.File.ReadAllText(path))));

        book.Errors.Should().BeEmpty();
        variants.All.SelectMany(variant => variant.Traits).Should().NotBeEmpty().And.OnlyContain(id => book.Find(id) != null);
    }
}
