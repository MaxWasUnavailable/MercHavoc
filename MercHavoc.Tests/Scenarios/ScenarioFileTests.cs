using System.IO;
using FluentAssertions;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Scenarios;

public class ScenarioFileTests
{
    private const string Mech = "mech-guid";
    private const string Scout = "scout-guid";
    private const string Gun = "gun-guid";
    private const string Plate = "plate-guid";

    private static readonly ContentCatalog Content = new([
        new ContentItem(Mech, ContentKind.Vehicle, WeaponMounts: 2, ModuleMounts: 3),
        new ContentItem(Scout, ContentKind.Vehicle, WeaponMounts: 4, ModuleMounts: 3),
        new ContentItem(Gun, ContentKind.Equipment),
        new ContentItem(Plate, ContentKind.Module)
    ]);

    private static string File(string chassis = Mech, string weapon = Gun) => $$"""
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
                { "name": "Pothole", "chassis": "{{Scout}}", "condition": 1.0 }
              ],
              "gear": [ { "item": "{{Gun}}", "count": 2 } ]
            }
          ]
        }
        """;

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
            Gear = new[] { new GearStock(Gun, 2) }
        });
        scenario.Units.Should().HaveCount(2);
        scenario.Units[0].Should().BeEquivalentTo(new
        {
            Name = "Creaker",
            Chassis = Mech,
            Condition = 0.5,
            Weapons = new[] { new WeaponFit(1, Gun) },
            Modules = new[] { new ModuleFit(0, 0, Plate) }
        });
        scenario.Units[1].Weapons.Should().BeEmpty();
        scenario.Validate(Content).Should().BeEmpty();
    }

    [Test]
    public void Validate_ReportsUnknownReferences()
    {
        var scenario = ScenarioFile.Parse(File(chassis: "no-such-mech", weapon: "no-such-gun")).Scenarios[0];

        scenario.Validate(Content).Should().BeEquivalentTo(
            "Scenario 'broke', unit 'Creaker': unknown chassis 'no-such-mech'",
            "Scenario 'broke', unit 'Creaker': unknown weapon 'no-such-gun'");
    }

    [Test]
    public void Parse_ReportsAMalformedFileInsteadOfThrowing()
    {
        var file = ScenarioFile.Parse("""{ "schemaVersion": 1, "scenarios": [ { "id": "broke", """);

        file.Scenarios.Should().BeEmpty();
        file.Errors.Should().ContainSingle().Which.Should().StartWith("Invalid scenario file:");
    }

    [Test]
    public void ShippedScenarios_Parse()
    {
        var file = ScenarioFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "scenarios.json")));

        file.Errors.Should().BeEmpty();
        file.Scenarios.Should().NotBeEmpty();
    }
}
