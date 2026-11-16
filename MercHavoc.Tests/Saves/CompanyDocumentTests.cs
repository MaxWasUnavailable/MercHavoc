using System.Collections.Generic;
using System.Text.RegularExpressions;
using FluentAssertions;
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
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 0.5, ["gun-guid"]), new SectionCondition("arm-right", 0.75, 1, [])]);
        company.Advance(30, new UpkeepRates(1000, 500, new Dictionary<string, int>()));
        company.Retire();

        var read = CompanyDocument.Read(Write(company));

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(company);
        read.Company!.Timeline.Jobs.Should().ContainSingle().Which.Should().BeOfType<RefitJob>()
            .Which.Change.Removed.Should().Contain(new GearStock("plate-guid", 1));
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
    [TestCase("{ \"SchemaVersion\": 7 }", CompanyReadFailure.UnsupportedVersion)]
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
