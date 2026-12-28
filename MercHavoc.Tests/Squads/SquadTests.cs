using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Pilots;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Squads;

public class SquadTests
{
    private const string Mech = "mech-guid";
    private const string Car = "car-guid";
    private const string Gun = "gun-guid";

    // Units 1 to 5: unit 4 in work, unit 5 a wreck. Each carries a gun, so a refit to an empty loadout is a job.
    internal static Company Outfit()
    {
        var spec = new UnitSpec("Unit", Mech, 1, [new WeaponFit(0, Gun)], []);
        var company = Company.Found(new StartingScenario("s", "S", "", 10000, [spec, spec, spec, spec, spec with { Chassis = Car }], []),
            BaseFixtures.Of(squad: 4, berths: 5));
        company.Refit(4, UnitLoadout.Empty, new RefitRates(5, 0));
        company.Wreck(5, 0.1);
        return company;
    }

    [TestCase(1, DeployRefusal.None)]
    [TestCase(9, DeployRefusal.NoSuchUnit)]
    [TestCase(4, DeployRefusal.InWork)]
    [TestCase(5, DeployRefusal.Wrecked)]
    public void Refusal_SaysWhyAUnitCantDeploy(int unitId, DeployRefusal refusal) =>
        Squad.Refusal(Outfit(), unitId).Should().Be(refusal);

    [Test]
    public void Squad_KeepsTheMainUnitOutOfTheSquadmates()
    {
        var squad = new Squad(2, [3, 2, 3, 1]);

        squad.Squadmates.Should().Equal(3, 1);
        squad.Units.Should().Equal(2, 3, 1);
    }

    [Test]
    public void OnRoster_DropsUnitsNoLongerOnTheRoster()
    {
        var squad = new Squad(9, [2, 8, 3]).OnRoster(Outfit());

        squad.Main.Should().BeNull();
        squad.Squadmates.Should().Equal(2, 3);
    }

    [Test]
    public void Document_RoundTripsTheSquad()
    {
        var json = JsonConvert.SerializeObject(SquadDocument.From(new Squad(1, [3, 2])));
        var read = SquadDocument.Read(json);

        read.Failure.Should().Be(SquadReadFailure.None);
        read.Squad!.Main.Should().Be(1);
        read.Squad.Squadmates.Should().Equal(3, 2);
    }

    [Test]
    public void Pilots_FlyOneSquadmateEach_AndAreKeptWithTheSquad()
    {
        var squad = new Squad(1, [3, 2, 4], new Dictionary<int, int> { [1] = 9, [3] = 7, [2] = 7, [4] = 8, [5] = 6 });

        squad.Pilots.Should().Equal(new Dictionary<int, int> { [3] = 7, [4] = 8 });
        SquadDocument.Read(JsonConvert.SerializeObject(SquadDocument.From(squad))).Squad!.Pilots.Should().Equal(squad.Pilots);
        squad.OnRoster(Outfit()).Pilots.Should().BeEmpty("the outfit has no pilots");
    }

    [Test]
    public void OnRoster_KeepsTheSeatsOfPilotsStillInTheOutfit()
    {
        var company = PilotFixtures.Outfit(pilots: PilotFixtures.Founding);
        var squad = new Squad(null, [1], new Dictionary<int, int> { [1] = 1 });

        squad.OnRoster(company).Pilots.Should().Equal(squad.Pilots);
        company.Dismiss(1);
        squad.OnRoster(company).Pilots.Should().BeEmpty();
    }

    [Test]
    public void Document_ReportsMissingUnsupportedAndMalformedDocuments()
    {
        SquadDocument.Read(null).Failure.Should().Be(SquadReadFailure.Missing);
        SquadDocument.Read("""{ "SchemaVersion": 99, "Squadmates": [] }""").Failure.Should().Be(SquadReadFailure.UnsupportedVersion);
        SquadDocument.Read("""{ "SchemaVersion": 2, "Squadmates": [] }""").Failure.Should().Be(SquadReadFailure.UnsupportedVersion);
        SquadDocument.Read("[]").Failure.Should().Be(SquadReadFailure.Malformed);
    }

    [Test]
    public void Report_ListsTheLosses()
    {
        var report = new SquadReport([new SquadmateOutcome(2, false, 0.5, 1), new SquadmateOutcome(3, true, 0, 0)]);

        report.Losses.Should().Equal(3);
    }
}
