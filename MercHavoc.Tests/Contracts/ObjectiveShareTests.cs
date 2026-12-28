using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Tests.Reputations;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Contracts;

public class ObjectiveShareTests
{
    private const string Cargo = """{ "id": "Obj_Cargo", "label": "Destroy Cargo", "required": true, "count": 8, "need": 5 }""";
    private const string Rest = """{ "id": "rest", "kind": "rest", "label": "Destroy the rest", "required": false, "of": "Obj_Cargo" }""";
    private const string Radar = """{ "id": "Obj_Radar", "label": "Destroy Radar", "required": true }""";
    private const string Sam = """{ "id": "Obj_SAM", "label": "Destroy SAM", "required": false }""";

    private static readonly ObjectiveShare Share = new(8, 5);

    // A template of 2000 + 1000 per difficulty, with 0.8 of it for the share and 0.25 for the rest.
    private static ContractFile Parse(params string[] objectives) =>
        ContractFixtures.Parse(ContractFixtures.Json
            .Replace("\"roundTo\": 50,", "\"roundTo\": 50, \"shareFactor\": 0.8, \"restFactor\": 0.25,")
            .Replace("\"templates\": [", $$"""
                "templates": [
                    {
                      "id": "stores", "name": "Stores", "mission": "CA_TownTurmoil", "region": "Canyons", "map": "Small Town", "type": "installations",
                      "native": "industrial", "employers": ["militia"], "targets": ["industrial"],
                      "objectives": [ {{string.Join(", ", objectives)}} ],
                      "difficulty": { "min": 2, "max": 2 }, "days": 2, "basePay": 2000
                    },
                """));

    private static List<Contract> Generated(params string[] objectives)
    {
        var file = Parse(objectives);
        file.Errors.Should().BeEmpty();
        var content = file.Content!;
        var generator = new ContractGenerator(content, [content.Template("stores")!]);
        return Enumerable.Range(0, 20).SelectMany(seed => generator.Generate(seed, 2)).ToList();
    }

    private static Contract Stores() => Generated(Cargo, Rest)[0];

    private static ObjectiveCheck RestCheck() => ObjectiveCheck.For(Stores().Objectives[1]);

    private static ObjectiveInput Pieces(int total, int done, int lost = 0) => new(1, null) { Pieces = new PieceTally(total, done, lost) };

    [Test]
    public void State_CompletesAtTheShareAndFailsOnceItIsOutOfReach()
    {
        Share.State(new PieceTally(8, 4, 3)).Should().Be(ObjectiveCheckState.Active);
        Share.State(new PieceTally(8, 5, 3)).Should().Be(ObjectiveCheckState.Completed);
        Share.State(new PieceTally(8, 4, 4)).Should().Be(ObjectiveCheckState.Failed);
        Share.Progress(new PieceTally(8, 7, 0)).Should().Be(5);
    }

    [Test]
    public void RestCheck_CountsThePiecesBeyondTheShare()
    {
        var check = RestCheck();
        check.Should().BeEquivalentTo(new { Label = "Destroy the rest", Progress = 0, Quota = 3 });

        check.Update(Pieces(8, 3));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 0 });
        check.Update(Pieces(8, 5));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 0 });
        check.Update(Pieces(8, 7));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 2 });
        check.Update(Pieces(8, 8));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Progress = 3 });
    }

    [Test]
    public void RestCheck_FailsOnceNoPieceIsLeft()
    {
        var check = RestCheck();

        check.Update(Pieces(8, 6, 1));
        check.State.Should().Be(ObjectiveCheckState.Active);
        check.Update(Pieces(8, 7, 1));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Failed, Progress = 2 });
    }

    [TestCase("""{ "id": "Obj_Cargo", "label": "Destroy Cargo", "required": true, "need": 5 }""", Rest, "count and need")]
    [TestCase("""{ "id": "Obj_Cargo", "label": "Destroy Cargo", "required": true, "count": 8, "need": 8 }""", Rest, "less than its count")]
    [TestCase("""{ "id": "Obj_Cargo", "label": "Destroy Cargo", "required": false, "count": 8, "need": 5 }""", Rest, "required")]
    [TestCase(Cargo, Sam, "needs a rest")]
    [TestCase("""{ "id": "Obj_Cargo", "label": "Destroy Cargo", "required": true }""", Rest, "must name an objective")]
    [TestCase(Cargo, """{ "id": "rest", "kind": "rest", "label": "Destroy the rest", "required": true, "of": "Obj_Cargo" }""", "bonus")]
    [TestCase(Cargo, """{ "id": "rest", "kind": "rest", "label": "Destroy the rest", "of": "Obj_Cargo", "stage": 2 }""", "same stage")]
    public void Parse_RejectsAShareThatDoesNotAddUp(string own, string rest, string problem) =>
        Parse(Radar, own, rest).Errors.Should().Contain(e => e.Contains(problem));

    [Test]
    public void Parse_RejectsACountTheHandMadeMapDoesNotHave()
    {
        var json = ContractFixtures.OnLayout.Replace("""{ "id": "Obj_Cargo", "label": "Destroy Cargo", "required": false }""", $"{Cargo}, {Rest}");

        ContractFixtures.Parse(json).Errors.Should().Contain(e => e.Contains("Obj_Cargo") && e.Contains("count 8"));
    }

    [Test]
    public void Generate_TakesTheRestAlongWithItsObjectiveAndSplitsThePay()
    {
        var contracts = Generated(Radar, Sam, Cargo, Rest);

        var shared = contracts.Where(c => c.Objectives.Any(o => o.Id == "Obj_Cargo")).ToList();
        shared.Should().NotBeEmpty().And.OnlyContain(c => c.Objectives.Any(o => o.Id == "rest"));
        shared.Should().OnlyContain(c => c.Pay == 3200 && c.PayPerPiece == 350, "4000 is split into 3200 and 1000 over 3 pieces");
        shared.Should().OnlyContain(c => c.Objectives.Count(o => o.Id != "rest") >= 2);
        contracts.Except(shared).Should().NotBeEmpty().And.OnlyContain(c => c.Pay == 4000 && c.PayPerPiece == 0 && c.Objectives.All(o => o.Id != "rest"));
    }

    [Test]
    public void Generate_PutsATwistsPayFactorOnThePayPerPiece()
    {
        var content = Parse(Cargo, Rest).Content!;
        var generator = new ContractGenerator(content, [content.Template("stores")!], twists: TwistFixtures.Only("solo"));

        generator.Generate(0, 2).Should().NotBeEmpty().And.OnlyContain(c => c.Pay == 4800 && c.PayPerPiece == 500);
    }

    [Test]
    public void Settle_PaysEachPieceBeyondTheShare()
    {
        var contract = Stores();

        Settled(contract, new MissionReport(ContractEnding.Completed, 0)).Should().BeEquivalentTo(new { Pay = 3200, Bonus = 0 });
        Settled(contract, new MissionReport(ContractEnding.Completed, 0) { RestPieces = 2 }).Should().BeEquivalentTo(new { Pay = 3900, Bonus = 700 });
        Settled(contract, new MissionReport(ContractEnding.Completed, 1) { RestPieces = 9 }).Should().BeEquivalentTo(new { Pay = 4250, Bonus = 1050 });
        Settled(contract, new MissionReport(ContractEnding.UnitLost, 0) { RestPieces = 2 }).Should().BeEquivalentTo(new { Pay = 0, Bonus = 0 });
    }

    private static ContractRecord Settled(Contract contract, MissionReport report)
    {
        var book = new ContractBook(1, [contract], null, ReputationFixtures.Reputation(), []);
        book.Accept(contract.Id);
        return book.Settle(report, CalendarDate.First);
    }

    [Test]
    public void Sheet_ShowsTheShareTheRestAndWhatAPiecePays()
    {
        var contract = Stores();
        var sheet = ContractSheet.Of(contract, ObjectiveSummary.Lines(contract.Objectives), ReputationFixtures.Reputation(), 4, []);

        sheet.Single(s => s.Kind == SheetSectionKind.Objectives).Rows.Should().Equal(
            new SheetRow("Objective", "Destroy Cargo (5\u00A0of\u00A08)"), new SheetRow("Bonus", "Destroy the rest\u00A0×3"));
        sheet.Single(s => s.Kind == SheetSectionKind.Completed).Rows.Take(2).Should().Equal(
            new SheetRow("Pay", "3,200 Scrip"), new SheetRow("Per Extra Piece", "+350 Scrip"));
        sheet.SelectMany(s => s.Rows).Should().NotContain(r => r.Name == "Per Bonus");
    }

    [Test]
    public void Contract_KeepsItsShareWhenStored()
    {
        var contract = Stores();

        var read = JsonConvert.DeserializeObject<Contract>(JsonConvert.SerializeObject(contract))!;

        read.PayPerPiece.Should().Be(contract.PayPerPiece);
        read.Objectives.Should().Equal(contract.Objectives);
        read.Rest.Should().Be(contract.Objectives[1]);
    }
}
