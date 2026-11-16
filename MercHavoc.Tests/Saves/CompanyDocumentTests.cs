using System.Collections.Generic;
using System.Text.RegularExpressions;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Saves;

public class CompanyDocumentTests
{
    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 5000,
        [new UnitSpec("Creaker", "mech-guid", 0.5, [new WeaponFit(1, "gun-guid")], [new ModuleFit(0, 0, "plate-guid")])],
        [new GearStock("gun-guid", 2)]);

    private static string Write(Company company) => JsonConvert.SerializeObject(CompanyDocument.From(company), Formatting.Indented);

    [Test]
    public void Read_RestoresAWrittenCompany()
    {
        var company = Company.Found(Scenario);
        company.Refit(1, UnitLoadout.Empty with { Supports = [new SupportFit(2, "gun-guid")], WeaponGroups = [new WeaponGroup(true, [0, 1])] },
            new RefitRates(40, 0), new EngineeringBay(1));
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 0.5, ["gun-guid"], [1]), new SectionCondition("arm-right", 0.75, 1, [])]);
        company.AddUnit("Rattler", "mech-guid", UnitLoadout.Empty with { Weapons = [new WeaponFit(0, "gun-guid")] }, "mech-g2");
        company.Advance(30, new UpkeepRates(1000, 500, new Dictionary<string, int>()));
        company.Retire();

        var read = CompanyDocument.Read(Write(company));

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(company);
        read.Company!.Units[1].Variant.Should().Be("mech-g2");
        read.Company.Timeline.Jobs.Should().ContainSingle().Which.Should().BeOfType<RefitJob>()
            .Which.Change.Removed.Should().Contain(new GearStock("plate-guid", 1));
    }

    [Test]
    public void Read_RestoresRepairsWrecksChassisPiecesAndTheDebrief()
    {
        var company = Company.Found(Scenario);
        var piece = new LootEntry(new Salvage(SalvageKind.ChassisPiece, "car-guid"), 1);
        var rules = new DebriefRules(new LossRules(1, 1, 0.1, 0, 1), new SalvageRules(2, new Dictionary<string, int>(), 0.3, [piece], 1),
            new LootTables(new Dictionary<string, IReadOnlyList<LootEntry>> { ["Hound"] = [piece] }));
        var record = new ContractRecord("c1", "Raid", "militia", "Militia", ContractEnding.UnitLost, 2000, -1, 2, CalendarDate.First, 500);
        Debriefing.Resolve(company, record, new MissionOutcome(1, false, [], [new CoreKill("Hound")], 100), rules, id => id);
        company.AddChassisPieces("car-guid", 1, rules.Salvage, id => id);
        company.AddUnit("Spare", "mech-guid");
        company.RecordSections(2, [new SectionCondition("arm-left", 0.5, 1, [])]);
        company.Repair(2, new RepairRates(100, 0, 2, 3, 0, 0), new EngineeringBay(1));

        var read = CompanyDocument.Read(Write(company));

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(company);
        read.Company!.Units[0].Wrecked.Should().BeTrue();
        read.Company.Timeline.Jobs.Should().ContainSingle().Which.Should().BeOfType<RepairJob>().Which.Parts.Should().Equal("arm-left");
    }

    [Test]
    public void Read_ReadsVersion6AsHavingNoDebriefOrPieces()
    {
        var company = Company.Found(Scenario);
        var version6 = Write(company).Replace($"\"SchemaVersion\": {CompanyDocument.CurrentSchemaVersion}", "\"SchemaVersion\": 6");

        var read = CompanyDocument.Read(version6);

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(company);
    }

    [Test]
    public void Read_ReadsVersion4AsHavingNoJobs()
    {
        const string version4 = """
            {
              "SchemaVersion": 4,
              "ScenarioId": "broke",
              "Day": 12,
              "Units": [ { "Id": 1, "Name": "Creaker", "Chassis": "mech-guid", "Condition": 0.5,
                           "Weapons": [ { "Mount": 1, "Item": "gun-guid" } ],
                           "Modules": [ { "Mount": 0, "Slot": 0, "Item": "plate-guid" } ] } ],
              "SelectedUnit": 1,
              "Stock": [ { "Item": "gun-guid", "Count": 2 } ],
              "Ledger": [ { "Day": 1, "Kind": "Founding", "Amount": 5000, "Description": "Starting funds" } ]
            }
            """;

        var read = CompanyDocument.Read(version4);

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(Company.Found(Scenario), options => options.Excluding(company => company.Date));
        read.Company!.Timeline.Jobs.Should().BeEmpty();
    }

    [Test]
    public void Read_MigratesVersion1()
    {
        const string version1 = """
            {
              "SchemaVersion": 1,
              "ScenarioId": "broke",
              "Funds": 5000,
              "Units": [ { "Name": "Creaker", "Chassis": "mech-guid", "Condition": 0.5,
                           "Weapons": [ { "Mount": 1, "Item": "gun-guid" } ],
                           "Modules": [ { "Mount": 0, "Slot": 0, "Item": "plate-guid" } ] } ],
              "Gear": [ { "Item": "gun-guid", "Count": 2 } ]
            }
            """;

        var read = CompanyDocument.Read(version1);

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(Company.Found(Scenario));
    }

    [Test]
    public void Read_MigratesVersion2()
    {
        const string version2 = """
            {
              "SchemaVersion": 2,
              "ScenarioId": "broke",
              "Day": 12,
              "Units": [ { "Name": "Creaker", "Chassis": "mech-guid", "Condition": 0.5,
                           "Weapons": [ { "Mount": 1, "Item": "gun-guid" } ],
                           "Modules": [ { "Mount": 0, "Slot": 0, "Item": "plate-guid" } ] } ],
              "Gear": [ { "Item": "gun-guid", "Count": 2 } ],
              "Ledger": [ { "Day": 1, "Kind": "Founding", "Amount": 5000, "Description": "Starting funds" } ]
            }
            """;

        var read = CompanyDocument.Read(version2);

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(Company.Found(Scenario), options => options.Excluding(company => company.Date));
        read.Company!.Date.Should().Be(new CalendarDate(12));
    }

    [Test]
    public void Read_ReadsVersion5AsUndamaged()
    {
        var company = Company.Found(Scenario);
        var version5 = Regex.Replace(Write(company), @"\s*""Sections"": \[\],", "")
            .Replace($"\"SchemaVersion\": {CompanyDocument.CurrentSchemaVersion}", "\"SchemaVersion\": 5");

        var read = CompanyDocument.Read(version5);

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company!.Units[0].Sections.Should().BeEmpty();
    }

    [Test]
    public void Read_ReadsVersion3AsIs()
    {
        var company = Company.Found(Scenario);
        var version3 = Write(company).Replace($"\"SchemaVersion\": {CompanyDocument.CurrentSchemaVersion}", "\"SchemaVersion\": 3");

        var read = CompanyDocument.Read(version3);

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(company);
    }

    [TestCase(null, CompanyReadFailure.Missing)]
    [TestCase("{ \"SchemaVersion\": 11 }", CompanyReadFailure.UnsupportedVersion)]
    [TestCase("{ \"SchemaVersion\": 8 }", CompanyReadFailure.UnsupportedVersion)]
    [TestCase("{ \"SchemaVersion\": 9 }", CompanyReadFailure.UnsupportedVersion)]
    [TestCase("{ \"SchemaVersion\": 5, \"Day\": ", CompanyReadFailure.Malformed)]
    [TestCase("{ \"SchemaVersion\": 5, \"Day\": 0 }", CompanyReadFailure.Malformed)]
    [TestCase("{ \"SchemaVersion\": 5, \"Day\": 1, \"Units\": [ { \"Id\": 1 }, { \"Id\": 1 } ] }", CompanyReadFailure.Malformed)]
    [TestCase("{ \"SchemaVersion\": 5, \"Day\": 1, \"Jobs\": [ { \"Kind\": \"Refit\", \"Unit\": 9, \"StartDay\": 1, \"CompletesDay\": 3 } ] }",
        CompanyReadFailure.Malformed)]
    [TestCase("[]", CompanyReadFailure.Malformed)]
    public void Read_RefusesWhatItCantRead(string? json, CompanyReadFailure failure)
    {
        var read = CompanyDocument.Read(json);

        read.Company.Should().BeNull();
        read.Failure.Should().Be(failure);
        read.Detail.Should().NotBeEmpty();
    }
}
