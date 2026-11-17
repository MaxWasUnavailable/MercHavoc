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

    [Test]
    public void Read_LoadsContractsStoredWithoutABriefing()
    {
        var json = JsonConvert.SerializeObject(ContractsDocument.From(new ContractBook(1, [ContractFixtures.Contract()], null,
            new Dictionary<string, int>(), [])));
        var old = Newtonsoft.Json.Linq.JObject.Parse(json);
        ((Newtonsoft.Json.Linq.JObject)old["Board"]![0]!).Remove("Briefing");

        var read = ContractsDocument.Read(old.ToString());

        read.Failure.Should().Be(ContractsReadFailure.None);
        read.Book!.Board.Single().Should().BeEquivalentTo(ContractFixtures.Contract());
        read.Book.Board.Single().Briefing.Should().BeNull();
    }

    [Test]
    public void Read_LoadsContractsStoredWithoutAType()
    {
        var contract = ContractFixtures.Contract() with { Type = "strike" };
        var json = JsonConvert.SerializeObject(ContractsDocument.From(new ContractBook(1, [contract], null, new Dictionary<string, int>(), [])));
        var old = Newtonsoft.Json.Linq.JObject.Parse(json);
        ((Newtonsoft.Json.Linq.JObject)old["Board"]![0]!).Remove("Type");

        var read = ContractsDocument.Read(old.ToString());

        read.Failure.Should().Be(ContractsReadFailure.None);
        read.Book!.Board.Single().Should().BeEquivalentTo(contract with { Type = null });
    }

    [Test]
    public void Read_LoadsAVersion1DocumentAsContractsWithoutAForce()
    {
        var json = JsonConvert.SerializeObject(ContractsDocument.From(new ContractBook(1, [ContractFixtures.Contract()],
            ContractFixtures.Contract() with { Id = "c-2" }, new Dictionary<string, int>(), [])));
        var old = Newtonsoft.Json.Linq.JObject.Parse(json);
        old["SchemaVersion"] = 1;
        ((Newtonsoft.Json.Linq.JObject)old["Board"]![0]!).Remove("Force");
        ((Newtonsoft.Json.Linq.JObject)old["Accepted"]!).Remove("Force");

        var read = ContractsDocument.Read(old.ToString());

        read.Failure.Should().Be(ContractsReadFailure.None);
        read.Book!.Board.Single().Force.Should().BeNull();
        read.Book.Accepted!.Force.Should().BeNull();
        JsonConvert.SerializeObject(ContractsDocument.From(read.Book)).Should().Contain($"\"SchemaVersion\":{ContractsDocument.CurrentSchemaVersion}");
    }

    [Test]
    public void Read_LoadsAVersion2DocumentAsContractsWithTheGamesObjectivesOnly()
    {
        var json = JsonConvert.SerializeObject(ContractsDocument.From(new ContractBook(1, [ContractFixtures.Contract()], null,
            new Dictionary<string, int>(), [])));
        var old = Newtonsoft.Json.Linq.JObject.Parse(json);
        old["SchemaVersion"] = 2;
        foreach (var objective in old["Board"]![0]!["Objectives"]!.Children<Newtonsoft.Json.Linq.JObject>())
            objective.Remove("Spec");

        var read = ContractsDocument.Read(old.ToString());

        read.Failure.Should().Be(ContractsReadFailure.None);
        read.Book!.Board.Single().Objectives.Should().BeEquivalentTo(ContractFixtures.Contract().Objectives)
            .And.OnlyContain(o => o.Spec == null);
    }

    [Test]
    public void Read_LoadsForceSpawnsStoredWithoutAnEntryAsGround()
    {
        var pod = ForceFixtures.Spawn() with { Entry = ForceEntry.Pod };
        var json = JsonConvert.SerializeObject(ContractsDocument.From(new ContractBook(1, [],
            ContractFixtures.Contract() with { Force = ForceFixtures.Force() with { Start = [pod] } }, new Dictionary<string, int>(), [])));
        json.Should().Contain("\"Entry\":\"Pod\"");
        var old = Newtonsoft.Json.Linq.JObject.Parse(json);
        ((Newtonsoft.Json.Linq.JObject)old["Accepted"]!["Force"]!["Start"]![0]!).Remove("Entry");

        var read = ContractsDocument.Read(old.ToString());

        read.Book!.Accepted!.Force!.Start.Single().Entry.Should().Be(ForceEntry.Ground);
    }

    [Test]
    public void Read_ReportsMissingAndUnsupportedDocuments()
    {
        ContractsDocument.Read(null).Failure.Should().Be(ContractsReadFailure.Missing);
        ContractsDocument.Read("""{ "SchemaVersion": 99 }""").Failure.Should().Be(ContractsReadFailure.UnsupportedVersion);
        ContractsDocument.Read("[]").Failure.Should().Be(ContractsReadFailure.Malformed);
    }
}
