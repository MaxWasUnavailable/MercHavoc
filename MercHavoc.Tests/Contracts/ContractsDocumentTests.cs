using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Tests.Reputations;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Contracts;

public class ContractsDocumentTests
{
    [Test]
    public void RoundTrip_KeepsBoardAcceptedReputationAndHistory()
    {
        var accepted = ContractFixtures.Contract(600) with
        {
            Turned = true,
            Twist = new ContractTwist("order", null),
            Layout = "quarry",
            Force = ForceFixtures.Force(times: null, respawn: new ForceRespawn(2, 30)) with { Hostility = Hostility.KillSquad },
            Site = new ContractSite(313, 287),
            Points = [new ContractPoint("yard", new ContractSite(371, 125))],
            Objectives =
            [
                new ContractObjective("escort", "Escort", true, null) { ToSite = true },
                new ContractObjective("hold", "Hold out", true, ObjectiveSpec.Survive(180)),
                new ContractObjective("relay", "Reach the relay", false, ObjectiveSpec.Reach(new ForcePlacement(ForcePlacementKind.NearExtraction), 40)),
                new ContractObjective("depots", "Protect the depots", false, ObjectiveSpec.Protecting(new ProtectTerms(2, Losses: null, UntilCleared: true))),
                new ContractObjective("order", "Reach the pump", false, ObjectiveSpec.Reach(ForcePlacement.Sectors)) { Stage = 2, Hidden = true },
                new ContractObjective("yard", "Hold the yard", true, ObjectiveSpec.Protecting(new ProtectTerms(0, Seconds: 210)
                {
                    Unit = "escort", Guns = [new ContractSite(267, 330)]
                })) { Stage = 2 }
            ]
        };
        var board = ContractFixtures.Contract() with
        {
            Id = "c-2", Briefing = "Hit the gate.", MaxSquadmates = 1, Type = "assassination", Vars = new Dictionary<string, string> { ["goods"] = "fuel drums" },
            Objectives = [new ContractObjective("mark", "Assassinate the foreman", true, ObjectiveSpec.Destroy("target-squad"))]
        };
        var book = new ContractBook(-5, [board], accepted,
            ReputationFixtures.Reputation(21, 12, ("militia", 4), ("raiders", -9)),
            [
                new ContractRecord("c-0", "Town sweep", "militia", "Planetary Militia", ContractEnding.UnitLost, 0, -2, 2, new CalendarDate(3)),
                new ContractRecord("c-1", "Gateway raid", "militia", "Planetary Militia", ContractEnding.Completed, 7500, 3, 3, new CalendarDate(6), 500, 4,
                    new OppositionChange("raiders", "Scrap raiders", -5))
            ], new CalendarDate(6));

        var json = JsonConvert.SerializeObject(ContractsDocument.From(book));
        var read = ContractsDocument.Read(json, ReputationFixtures.Rules);

        read.Failure.Should().Be(ContractsReadFailure.None);
        read.Book.Should().BeEquivalentTo(book);
        json.Should().Contain("\"UnitLost\"").And.Contain("\"KillSquad\"");
    }

    [TestCase(1)]
    [TestCase(6)]
    [TestCase(99)]
    public void Read_RefusesAnotherSchemaVersion(int version)
    {
        var json = JsonConvert.SerializeObject(ContractsDocument.From(ContractBook.New(1, ReputationFixtures.Rules)));
        var other = Newtonsoft.Json.Linq.JObject.Parse(json);
        other["SchemaVersion"] = version;

        var read = ContractsDocument.Read(other.ToString(), ReputationFixtures.Rules);

        read.Failure.Should().Be(ContractsReadFailure.UnsupportedVersion);
        read.Detail.Should().Contain($"schema version {version}").And.Contain($"version {ContractsDocument.CurrentSchemaVersion}");
    }

    [Test]
    public void Read_ReportsMissingAndMalformedDocuments()
    {
        ContractsDocument.Read(null, ReputationFixtures.Rules).Failure.Should().Be(ContractsReadFailure.Missing);
        ContractsDocument.Read("[]", ReputationFixtures.Rules).Failure.Should().Be(ContractsReadFailure.Malformed);
    }
}
