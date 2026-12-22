using System.Collections.Generic;
using System.Text.RegularExpressions;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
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
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.Refit(1, UnitLoadout.Empty with { WeaponGroups = [new WeaponGroup(true, [0, 1])] },
            new RefitRates(40, 0));
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 0.5, ["gun-guid"], [1], []), new SectionCondition("arm-right", 0.75, 1, [], [], [])]);
        company.AddUnit("Rattler", "mech-guid", UnitLoadout.Empty with { Weapons = [new WeaponFit(0, "gun-guid")] }, "mech-g2");
        company.Rename(2, "Old Faithful");
        company.Advance(30, new UpkeepRates(1000, 500, new Dictionary<string, int>()));
        company.Retire();

        var read = CompanyDocument.Read(Write(company), BaseFixtures.Catalog);

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(company);
        read.Company!.Units[1].Variant.Should().Be("mech-g2");
        read.Company.Units[1].Name.Should().Be("Old Faithful");
        read.Company.Units[1].DefaultName.Should().Be("Rattler");
        read.Company.Timeline.Jobs.Should().ContainSingle().Which.Should().BeOfType<RefitJob>()
            .Which.Change.Removed.Should().Contain(new GearStock("plate-guid", 1));
    }

    [Test]
    public void Read_RestoresRepairsWrecksChassisPiecesAndTheDebrief()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        var piece = new LootEntry(new Salvage(SalvageKind.ChassisPiece, "car-guid"), 1);
        var rules = new DebriefRules(new LossRules(1, 1, 0.1, 0, 1), new SalvageRules(2, new Dictionary<string, int>(), 0.3, [piece], 1),
            new LootTables(new Dictionary<string, IReadOnlyList<LootEntry>> { ["Hound"] = [piece] }));
        var record = new ContractRecord("c1", "Raid", "militia", "Militia", ContractEnding.UnitLost, 2000, -1, 2, CalendarDate.First, 500, -4,
            new OppositionChange("raiders", "Dune raiders", -5));
        Debriefing.Resolve(company, record, new MissionOutcome(1, false, [], [new CoreKill("Hound")], 100), rules);
        company.Debrief = company.Debrief! with { SalvagePool = [new Salvage(SalvageKind.ChassisPiece, "car-guid", "car-x")] };
        company.ChassisPieces.Add(new ChassisPiece("car-guid"), 1);
        company.ChassisPieces.Add(new ChassisPiece("car-guid", "car-x"), 1);
        company.AddUnit("Spare", "mech-guid");
        company.RecordSections(2, [new SectionCondition("arm-left", 0.5, 1, [], [], [])]);
        company.Repair(2, new RepairRates(100, 0, 2, 3, 0, 0));

        var read = CompanyDocument.Read(Write(company), BaseFixtures.Catalog);

        read.Failure.Should().Be(CompanyReadFailure.None);
        read.Company.Should().BeEquivalentTo(company);
        read.Company!.Units[0].Wrecked.Should().BeTrue();
        read.Company.ChassisPieces.Count(new ChassisPiece("car-guid", "car-x")).Should().Be(1);
        read.Company.Debrief!.SalvagePool.Should().Contain(new Salvage(SalvageKind.ChassisPiece, "car-guid", "car-x"));
        read.Company.Timeline.Jobs.Should().ContainSingle().Which.Should().BeOfType<RepairJob>().Which.Parts.Should().Equal("arm-left");
    }

    [TestCase(null, CompanyReadFailure.Missing)]
    [TestCase("{ \"SchemaVersion\": 17 }", CompanyReadFailure.UnsupportedVersion)]
    [TestCase("{ \"SchemaVersion\": 15 }", CompanyReadFailure.UnsupportedVersion)]
    [TestCase("{ \"Day\": 1 }", CompanyReadFailure.UnsupportedVersion)]
    [TestCase("{ \"SchemaVersion\": 16, \"Day\": ", CompanyReadFailure.Malformed)]
    [TestCase("{ \"SchemaVersion\": 16, \"Day\": 0 }", CompanyReadFailure.Malformed)]
    [TestCase("{ \"SchemaVersion\": 16, \"Day\": 1, \"Units\": [ { \"Id\": 1 }, { \"Id\": 1 } ] }", CompanyReadFailure.Malformed)]
    [TestCase("{ \"SchemaVersion\": 16, \"Day\": 1, \"Jobs\": [ { \"Kind\": \"Refit\", \"Unit\": 9, \"StartDay\": 1, \"CompletesDay\": 3 } ] }",
        CompanyReadFailure.Malformed)]
    [TestCase("[]", CompanyReadFailure.Malformed)]
    public void Read_RefusesWhatItCantRead(string? json, CompanyReadFailure failure)
    {
        var read = CompanyDocument.Read(json, BaseFixtures.Catalog);

        read.Company.Should().BeNull();
        read.Failure.Should().Be(failure);
        read.Detail.Should().NotBeEmpty();
    }
}
