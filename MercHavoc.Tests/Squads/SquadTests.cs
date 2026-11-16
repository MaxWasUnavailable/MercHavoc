using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Squads;

public class SquadTests
{
    private const string Mech = "mech-guid";
    private const string Car = "car-guid";
    private const string Gun = "gun-guid";

    // Units 1 to 5; unit 1 is selected. Each carries a gun, so a refit to an empty loadout is a job.
    private static Company Outfit()
    {
        var spec = new UnitSpec("Unit", Mech, 1, [new WeaponFit(0, Gun)], []);
        return Company.Found(new StartingScenario("s", "S", "", 10000, [spec, spec, spec, spec, spec with { Chassis = Car }], []));
    }

    private static void PutInWork(Company company, int unitId) =>
        company.Refit(unitId, UnitLoadout.Empty, new RefitRates(5, 0), new EngineeringBay(5));

    [Test]
    public void Add_ADeployableUnit_JoinsTheSquadInOrder()
    {
        var company = Outfit();
        var squad = new Squad();

        squad.Add(company, 3).Should().Be(LancemateRefusal.None);
        squad.Add(company, 2).Should().Be(LancemateRefusal.None);

        squad.Lancemates.Should().Equal(3, 2);
        squad.Deployable(company).Select(unit => unit.Id).Should().Equal(3, 2);
    }

    [TestCase(1, LancemateRefusal.SelectedUnit)]
    [TestCase(9, LancemateRefusal.NoSuchUnit)]
    [TestCase(4, LancemateRefusal.InWork)]
    [TestCase(5, LancemateRefusal.Wrecked)]
    public void Add_AUnitThatCantDeploy_IsRefused(int unitId, LancemateRefusal refusal)
    {
        var company = Outfit();
        PutInWork(company, 4);
        company.Wreck(5, 0.1);
        var squad = new Squad();

        squad.Add(company, unitId).Should().Be(refusal);

        squad.Lancemates.Should().BeEmpty();
    }

    [Test]
    public void Add_BeyondTheSquadSize_IsRefused()
    {
        var company = Outfit();
        var squad = new Squad();
        foreach (var unitId in new[] { 2, 3, 4 })
            squad.Add(company, unitId);

        squad.Add(company, 5).Should().Be(LancemateRefusal.SquadFull);
        squad.Add(company, 2).Should().Be(LancemateRefusal.AlreadyInSquad);

        squad.Lancemates.Should().Equal(2, 3, 4);
    }

    [Test]
    public void Deployable_LeavesOutUnitsThatCanNoLongerDeploy()
    {
        var company = Outfit();
        var squad = new Squad();
        foreach (var unitId in new[] { 2, 3, 4 })
            squad.Add(company, unitId);

        PutInWork(company, 3);
        company.SelectUnit(4);

        squad.Deployable(company).Select(unit => unit.Id).Should().Equal(2);
        squad.Lancemates.Should().Equal(2, 3, 4);
    }

    [Test]
    public void Prune_DropsUnitsNoLongerOnTheRoster()
    {
        var company = Outfit();
        var squad = new Squad([2, 9, 3]);

        squad.Prune(company).Should().Equal(9);

        squad.Lancemates.Should().Equal(2, 3);
    }

    [Test]
    public void Document_RoundTripsTheLancemates()
    {
        var json = JsonConvert.SerializeObject(SquadDocument.From(new Squad([3, 2])));
        var read = SquadDocument.Read(json);

        read.Failure.Should().Be(SquadReadFailure.None);
        read.Squad!.Lancemates.Should().Equal(3, 2);
    }

    [Test]
    public void Document_ReportsMissingUnsupportedAndMalformedDocuments()
    {
        SquadDocument.Read(null).Failure.Should().Be(SquadReadFailure.Missing);
        SquadDocument.Read("""{ "SchemaVersion": 99, "Lancemates": [] }""").Failure.Should().Be(SquadReadFailure.UnsupportedVersion);
        SquadDocument.Read("[]").Failure.Should().Be(SquadReadFailure.Malformed);
    }

    [Test]
    public void Report_ListsTheLosses()
    {
        var report = new SquadReport([new LancemateOutcome(2, false, 0.5, 1), new LancemateOutcome(3, true, 0, 0)]);

        report.Losses.Should().Equal(3);
    }

    [Test]
    public void Deployable_KeepsToAContractsSquadmateCap()
    {
        var company = Outfit();
        var squad = new Squad();
        foreach (var unitId in new[] { 2, 3, 4 })
            squad.Add(company, unitId);
        PutInWork(company, 2);

        squad.Deployable(company, 1).Select(unit => unit.Id).Should().Equal(3);
        squad.Deployable(company, 0).Should().BeEmpty();
    }
}