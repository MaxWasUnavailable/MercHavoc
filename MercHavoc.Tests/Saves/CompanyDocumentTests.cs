using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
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
        company.Advance(30, new UpkeepRates(1000, 500, new Dictionary<string, int>()));
        company.Retire();

        var read = CompanyDocument.Read(Write(company));

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(company);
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

    [TestCase(null, CompanyReadFailure.Missing)]
    [TestCase("{ \"SchemaVersion\": 3 }", CompanyReadFailure.UnsupportedVersion)]
    [TestCase("{ \"SchemaVersion\": 2, \"Day\": ", CompanyReadFailure.Malformed)]
    [TestCase("{ \"SchemaVersion\": 2, \"Day\": 0 }", CompanyReadFailure.Malformed)]
    [TestCase("[]", CompanyReadFailure.Malformed)]
    public void Read_RefusesWhatItCantRead(string? json, CompanyReadFailure failure)
    {
        var read = CompanyDocument.Read(json);

        read.Company.Should().BeNull();
        read.Failure.Should().Be(failure);
        read.Detail.Should().NotBeEmpty();
    }
}
