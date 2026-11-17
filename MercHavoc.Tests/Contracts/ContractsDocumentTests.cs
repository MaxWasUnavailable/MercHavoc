using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Contracts;

public class ContractsDocumentTests
{
    [Test]
    public void RoundTrip_KeepsBoardAcceptedStandingAndHistory()
    {
        var accepted = ContractFixtures.Contract(600) with
        {
            Force = ForceFixtures.Force(times: null, respawn: new ForceRespawn(2, 30)),
            Objectives =
            [
                new ContractObjective("hold", "Hold out", true, ObjectiveSpec.Survive(180)),
                new ContractObjective("relay", "Reach the relay", false, ObjectiveSpec.Reach(new ForcePlacement(ForcePlacementKind.NearExtraction), 40)),
                new ContractObjective("depots", "Protect the depots", false, ObjectiveSpec.Protecting(new ProtectTerms(2, Losses: null, UntilCleared: true)))
            ]
        };
        var board = ContractFixtures.Contract() with
        {
            Id = "c-2", Briefing = "Hit the gate.", MaxSquadmates = 1, Type = "assassination",
            Objectives = [new ContractObjective("mark", "Assassinate the foreman", true, ObjectiveSpec.Destroy("target-squad"))]
        };
        var book = new ContractBook(-5, [board], accepted,
            new Dictionary<string, int> { ["militia"] = 4 },
            [
                new ContractRecord("c-0", "Town sweep", "militia", "Planetary Militia", ContractEnding.UnitLost, 0, -2, 2, new CalendarDate(3)),
                new ContractRecord("c-1", "Gateway raid", "militia", "Planetary Militia", ContractEnding.Completed, 7500, 3, 3, new CalendarDate(6), 500)
            ]);

        var json = JsonConvert.SerializeObject(ContractsDocument.From(book));
        var read = ContractsDocument.Read(json);

        read.Failure.Should().Be(ContractsReadFailure.None);
        read.Book.Should().BeEquivalentTo(book);
        json.Should().Contain("\"UnitLost\"");
    }

    [TestCase(1)]
    [TestCase(5)]
    [TestCase(99)]
    public void Read_RefusesAnotherSchemaVersion(int version)
    {
        var json = JsonConvert.SerializeObject(ContractsDocument.From(new ContractBook(1, [ContractFixtures.Contract()], null,
            new Dictionary<string, int>(), [])));
        var other = Newtonsoft.Json.Linq.JObject.Parse(json);
        other["SchemaVersion"] = version;

        var read = ContractsDocument.Read(other.ToString());

        read.Failure.Should().Be(ContractsReadFailure.UnsupportedVersion);
        read.Detail.Should().Contain($"schema version {version}").And.Contain($"version {ContractsDocument.CurrentSchemaVersion}");
    }

    [Test]
    public void Read_ReportsMissingAndMalformedDocuments()
    {
        ContractsDocument.Read(null).Failure.Should().Be(ContractsReadFailure.Missing);
        ContractsDocument.Read("[]").Failure.Should().Be(ContractsReadFailure.Malformed);
    }
}
