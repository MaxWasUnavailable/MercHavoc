using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using static MercHavoc.Tests.Scenarios.TestContent;

namespace MercHavoc.Tests.Scenarios;

public class ScenarioFileTests
{
    private static readonly VariantBook Variants = new([
        new Variant("mech-g2", "Mech G-2", null, Mech, UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Rocket)] },
            [VariantAvailability.Scenarios]),
        new Variant("mech-shop", "Mech S-1", null, Mech, UnitLoadout.Empty, [VariantAvailability.Market])
    ]);

    private static string File(string chassis = Mech, string weapon = Gun, string extraUnit = "") => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "scenarios": [
            {
              "id": "broke",
              "name": "Broke",
              "blurb": "One mech, one car, no money.",
              "startingFunds": 1500,
              "units": [
                {
                  "name": "Creaker",
                  "chassis": "{{chassis}}",
                  "condition": 0.5,
                  "weapons": [ { "mount": 1, "item": "{{weapon}}" } ],
                  "modules": [ { "mount": 0, "slot": 0, "item": "{{Plate}}" } ]
                },
                { "name": "Pothole", "chassis": "{{Scout}}", "condition": 1.0 }{{extraUnit}}
              ],
              "gear": [ { "item": "{{Gun}}", "count": 2 } ]
            }
          ]
        }
        """;

    private static StartingScenario Scenario(string extraUnit) => ScenarioFile.Parse(File(extraUnit: extraUnit)).Scenarios.Single();

    [Test]
    public void Parse_ReadsAValidFile()
    {
        var file = ScenarioFile.Parse(File());

        file.Errors.Should().BeEmpty();
        var scenario = file.Scenarios.Should().ContainSingle().Subject;
        scenario.Should().BeEquivalentTo(new
        {
            Id = "broke",
            Name = "Broke",
            Blurb = "One mech, one car, no money.",
            StartingFunds = 1500,
            HasPicks = false
        });
        var start = scenario.Roll(0);
        start.Gear.Should().Equal(new GearStock(Gun, 2));
        start.Units.Should().HaveCount(2);
        start.Units[0].Should().BeEquivalentTo(new
        {
            Name = "Creaker",
            Chassis = Mech,
            Condition = 0.5,
            Weapons = new[] { new WeaponFit(1, Gun) },
            Modules = new[] { new ModuleFit(0, 0, Plate) },
            Variant = (string?)null
        });
        start.Units[1].Weapons.Should().BeEmpty();
        scenario.Validate(Catalog).Should().BeEmpty();
    }

    [Test]
    public void Validate_ReportsUnknownReferences()
    {
        var scenario = ScenarioFile.Parse(File(chassis: "no-such-mech", weapon: "no-such-gun")).Scenarios[0];

        scenario.Validate(Catalog).Should().BeEquivalentTo(
            "Scenario 'broke', unit 'Creaker': unknown chassis 'no-such-mech'",
            "Scenario 'broke', unit 'Creaker': unknown weapon 'no-such-gun'");
    }

    [Test]
    public void Validate_ReportsItemsTheChassisMountsDontTake()
    {
        var scenario = ScenarioFile.Parse(File(weapon: Rocket)).Scenarios[0];

        scenario.Validate(Catalog).Should().Equal("Scenario 'broke', unit 'Creaker': weapon mount 1 takes Ballistic items, not 'rocket-guid' (Rocket)");
    }

    [Test]
    public void Resolve_BuildsAUnitThatNamesAVariantAsIt()
    {
        var scenario = Scenario("""
            , { "name": "Rattler", "variant": "mech-g2", "condition": 0.8 }
            """);

        scenario.Validate(Catalog, Variants).Should().BeEmpty();
        scenario.Resolve(Catalog, Variants).Roll(0).Units[2].Should().BeEquivalentTo(new UnitSpec("Rattler", Mech, 0.8, [new WeaponFit(0, Rocket)], [],
            "mech-g2", ChassisChanges.None));
    }

    [Test]
    public void Parse_NamesAUnitOfAVariantWithoutANameAfterTheVariant()
    {
        var scenario = Scenario("""
            , { "variant": "mech-g2" }
            """);

        scenario.Validate(Catalog, Variants).Should().BeEmpty();
        scenario.Resolve(Catalog, Variants).Roll(0).Units[2].Name.Should().Be("Mech G-2");
        ScenarioFile.Parse(File(extraUnit: $$"""
            , { "chassis": "{{Scout}}" }
            """)).Errors.Should().Equal("Scenario 'broke', unit #3: the name is missing; only a unit of a variant may leave it out");
    }

    [Test]
    public void Validate_ReportsAVariantThatIsUnknownNotForScenariosOrOfAnotherChassis()
    {
        var scenario = Scenario($$"""
            ,
            { "name": "Ghost", "variant": "no-such-variant" },
            { "name": "Shopper", "variant": "mech-shop" },
            { "name": "Mixup", "variant": "mech-g2", "chassis": "{{Scout}}" }
            """);

        scenario.Validate(Catalog, Variants).Should().BeEquivalentTo(
            "Scenario 'broke', unit 'Ghost': unknown variant 'no-such-variant'",
            "Scenario 'broke', unit 'Shopper': variant 'mech-shop' isn't available to scenarios",
            "Scenario 'broke', unit 'Mixup': variant 'mech-g2' is built on chassis 'mech-guid', not 'scout-guid'");
    }

    [Test]
    public void Parse_RefusesAUnitOfAVariantWithItsOwnLoadout()
    {
        var file = ScenarioFile.Parse(File(extraUnit: $$"""
            , { "name": "Rattler", "variant": "mech-g2", "weapons": [ { "mount": 0, "item": "{{Gun}}" } ] }
            """));

        file.Scenarios.Should().BeEmpty();
        file.Errors.Should().Equal(
            "Scenario 'broke', unit 'Rattler': a unit of a variant takes its loadout from the variant; leave out weapons and modules");
    }

    [Test]
    public void Parse_ReportsAMalformedFileInsteadOfThrowing()
    {
        var file = ScenarioFile.Parse("""{ "schemaVersion": 1, "scenarios": [ { "id": "broke", """);

        file.Scenarios.Should().BeEmpty();
        file.Errors.Should().ContainSingle().Which.Should().StartWith("Invalid scenario file:");
    }

    [Test]
    public void ShippedScenarios_ParseAndNameShippedVariantsForScenarios()
    {
        var content = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content");
        var file = ScenarioFile.Parse(System.IO.File.ReadAllText(Path.Combine(content, "scenarios.json")));
        var variants = VariantBook.Parse(Directory.GetFiles(Path.Combine(content, "variants"), "*.json")
            .Select(path => (Path.GetFileName(path), System.IO.File.ReadAllText(path))));

        file.Errors.Should().BeEmpty();
        file.Scenarios.Should().NotBeEmpty();
        file.Scenarios.Single(s => s.Id == "scraping-by").HasPicks.Should().BeFalse();
        file.Scenarios.Should().Contain(s => s.HasPicks);
        file.Scenarios.Single(s => s.Id == "scraping-by").Roll(0).Damaged.Should().Equal("sensors", "comms", "artillery");
        file.Scenarios.Single(s => s.Id == "sight-unseen").Roll(0).PickedDamaged.Should().HaveCount(2);
        var named = file.Scenarios.SelectMany(s => s.Units).SelectMany(u => u.Options).Select(o => o.Value).Where(u => u.Variant != null).ToList();
        named.Should().NotBeEmpty();
        named.Should().OnlyContain(u => variants.Find(u.Variant!) != null && variants.Find(u.Variant!)!.AppearsIn(VariantAvailability.Scenarios));
    }
}
