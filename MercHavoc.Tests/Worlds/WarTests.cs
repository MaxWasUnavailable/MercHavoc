using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Reputations;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Worlds;

public class WarTests
{
    private const int Weeks = 104;
    private static readonly World Shipped = WorldFixtures.Shipped();

    [Test]
    public void PassTo_MovesOnceAWeekFromDayEight()
    {
        var war = War.New(Shipped, 7);

        war.PassTo(new CalendarDate(7));
        war.Week.Should().Be(0);
        war.Sectors.Should().OnlyContain(s => s.Holder == s.Sector.Holder && s.Contest == s.Sector.Contest);

        war.PassTo(new CalendarDate(8));
        war.PassTo(new CalendarDate(14));
        war.Week.Should().Be(1);
        war.PassTo(new CalendarDate(15));
        war.Week.Should().Be(2);
    }

    [TestCase(null)]
    [TestCase("militia")]
    [TestCase("coalition")]
    public void PassTo_KeepsHomesTheLimitAndAFront(string? helped)
    {
        var fronts = new List<int>();
        for (var seed = 0; seed < 300; seed++)
        {
            var war = War.New(Shipped, seed);
            var quiet = 0;
            for (var week = 1; week <= Weeks; week++)
            {
                var before = war.Sectors;
                var events = war.PassTo(Day(week)).ToList();
                foreach (var front in helped == null ? [] : war.Sectors.Where(s => s.IsHeldBy(helped) || s.IsAttackedBy(helped)).ToList())
                    events.AddRange(war.Shift(Day(week), new FrontMove(front.Sector.Id, helped, 1)));

                var states = war.Sectors;
                quiet = states.Any(s => s.Contest != null) ? 0 : quiet + 1;
                fronts.Add(states.Count(s => s.Contest != null));
                Assert.That(quiet, Is.LessThanOrEqualTo(4), $"weeks without a front, seed {seed}, week {week}");
                Assert.That(states.Where(s => s.Sector.Home).All(s => s.Holder == s.Sector.Holder && s.Contest == null), $"homes, seed {seed}, week {week}");
                Assert.That(states.All(s => s.Contest is null or { Front: >= 1 and <= 9 } && s.Contest?.By.IsHostileTo(s.Holder) != false), $"fronts, seed {seed}, week {week}");
                Assert.That(Shipped.Holders.Max(h => states.Count(s => s.Holder == h) + states.Count(s => s.Contest?.By == h)), Is.LessThanOrEqualTo(5), $"limit, seed {seed}, week {week}");
                Assert.That(states.Zip(before).Where(s => s.First.Holder != s.Second.Holder).Select(s => s.First.Sector.Id),
                    Is.EquivalentTo(events.Where(e => e.Kind == WarEventKind.Taken).Select(e => e.Sector.Id)), $"events, seed {seed}, week {week}");
            }
        }

        fronts.Should().OnlyContain(count => count <= 3);
        fronts.Average().Should().BeInRange(2, 3);
    }

    [Test]
    public void Read_GoesOnAsIfNeverSaved_AndCatchesUpLateAsWeekByWeek()
    {
        foreach (var seed in Enumerable.Range(0, 50))
        {
            var weekly = War.New(Shipped, seed);
            var saved = War.New(Shipped, seed);
            var events = new List<WarEvent>();
            for (var week = 1; week <= 40; week++)
            {
                events.AddRange(weekly.PassTo(Day(week)));
                saved = Reload(saved);
                saved.PassTo(Day(week));
            }

            var late = War.New(Shipped, seed);
            late.PassTo(Day(40)).Should().Equal(events);
            Json(late).Should().Be(Json(weekly));
            Json(saved).Should().Be(Json(weekly));
        }
    }

    [TestCase(9, "militia", 1, WarEventKind.Held, "militia")]
    [TestCase(1, "coalition", 1, WarEventKind.Taken, "coalition")]
    [TestCase(2, "coalition", 3, WarEventKind.Taken, "coalition")]
    public void Push_EndsAFrontAtEitherEnd_AndTheSectorRestsForFourWeeks(int front, string side, int segments, WarEventKind ending, string holder)
    {
        var war = War.New(Shipped, 7);
        var dunes = Contest(war, "open-dunes", front);

        var events = war.Push(new CalendarDate(3), new FrontMove("open-dunes", side, segments), "a");

        events.Select(e => e.Kind).Should().Equal(WarEventKind.Contract, ending);
        events[1].Should().Match<WarEvent>(e => e.Holder.Id == "militia" && e.Attacker.Id == "coalition" && e.Day == new CalendarDate(3));
        war.Of(dunes).Should().Match<SectorState>(s => s.Holder.Id == holder && s.Contest == null && s.RestUntil == 4);
    }

    [Test]
    public void Push_CountsAContractOnce_AndNothingWhereTheFrontIsOver()
    {
        var war = War.New(Shipped, 7);
        var dunes = Contest(war, "open-dunes", 5);
        var move = new FrontMove("open-dunes", "militia", 1);

        war.Push(new CalendarDate(1), move, "a");
        Reload(war).Push(new CalendarDate(1), move, "a").Should().BeEmpty();
        war.Push(new CalendarDate(1), move, "a").Should().BeEmpty();
        war.Of(dunes).Contest!.Front.Should().Be(6);

        war.Set(new SectorState(dunes, dunes.Holder, null));
        war.Push(new CalendarDate(1), move, "b").Should().BeEmpty();
        war.LastContract.Should().Be("b");
    }

    [TestCase("militia", "raiders", "militia")]
    [TestCase("uee", "coalition", "militia")]
    [TestCase("coalition", "raiders", "coalition")]
    [TestCase("holdouts", "militia", "coalition")]
    [TestCase("haulers", "raiders", null)]
    public void MoveOf_HelpsTheEmployersSideOrTheTargetsEnemy(string employer, string target, string? side)
    {
        var war = War.New(Shipped, 7);

        war.MoveOf(Shipped.Sector("open-dunes")!, employer, target).Should().Be(new FrontMove("open-dunes", side, side == null ? 0 : 1));
        war.MoveOf(Shipped.Sector("open-dunes")!, employer, target, false).Should().BeNull();
        war.MoveOf(Shipped.Sector("canyons")!, employer, target).Should().BeNull();
    }

    [Test]
    public void CountIn_CountsWhatTheWarLacks_AndRebuildsALostWar()
    {
        var book = ContractBook.New(7, ReputationFixtures.Reputation().Rules);
        var war = War.New(Shipped, 7);
        var generator = new ContractGenerator(ContractFixtures.Content(), ContractFixtures.Content().Templates);
        foreach (var day in new[] { 5, 8, 17, 30 })
        {
            book.PostBoard(generator, ContractFixtures.Content().Board, CalendarDate.First, _ => 0);
            book.Accept(book.Board[0].Id);
            war.PassTo(new CalendarDate(day));
            var front = war.Sectors.FirstOrDefault(s => s.Contest != null);
            book.Settle(new MissionReport(ContractEnding.Completed, 0), new CalendarDate(day),
                front == null ? null : new FrontMove(front.Sector.Id, front.Holder.Id, 1));
            book.CountIn(war);
            book.CountIn(war).Should().BeEmpty();
        }

        var stored = ContractsDocument.Read(JsonConvert.SerializeObject(ContractsDocument.From(book)), book.Reputation.Rules).Book!;
        stored.History.Should().Equal(book.History).And.Contain(r => r.Front != null);
        var lost = War.New(Shipped, 7);
        stored.CountIn(lost);
        Json(lost).Should().Be(Json(war));
        war.LastContract.Should().Be(book.History[^1].ContractId);
    }

    [TestCase("{", TestName = "Read_StartsOver_WhenMalformed")]
    [TestCase("""{ "SchemaVersion": 99 }""", TestName = "Read_StartsOver_ForAnotherVersion")]
    [TestCase("""{ "SchemaVersion": 1, "Week": 3, "Sectors": null }""", TestName = "Read_StartsOver_WithoutSectors")]
    public void Read_StartsOverFromTheFoundingDay(string json)
    {
        var read = WarDocument.Read(json, Shipped, 7);

        read.Problem.Should().NotBeNull();
        Json(read.War).Should().Be(Json(War.New(Shipped, 7)));
        WarDocument.Read(null, Shipped, 7).Problem.Should().BeNull();
    }

    [Test]
    public void Read_RefusesAStateASectorCantHave()
    {
        var war = War.New(Shipped, 7);
        var home = Shipped.Sector("militia-hq")!;
        war.Set(new SectorState(home, Shipped.Holder("hive")!, null));

        WarDocument.Read(Json(war), Shipped, 7).Problem.Should().Contain("militia-hq");
    }

    [Test]
    public void Parse_ReportsWhatTheWarCantBe()
    {
        WorldFixtures.Parse(WorldFixtures.Json.Replace("\"moves\": [25, 15, 20, 15, 25]", "\"moves\": [25, 15]").Replace("\"opening\": 6", "\"opening\": 10")).Errors
            .Should().HaveCount(2).And.Contain(e => e.Contains("war.moves")).And.Contain(e => e.Contains("war.opening"));
        WorldFixtures.Parse(WorldFixtures.Json.Replace("\"limit\": 3", "\"limit\": 2")).Errors.Should().ContainSingle(e => e.Contains("'hive'"));
    }

    private static CalendarDate Day(int week) => new(1 + 7 * week);

    private static Sector Contest(War war, string id, int front)
    {
        var sector = Shipped.Sector(id)!;
        war.Set(new SectorState(sector, sector.Holder, new SectorContest(sector.Contest!.By, front)));
        return sector;
    }

    private static string Json(War war) => JsonConvert.SerializeObject(WarDocument.From(war, News.None()));

    private static War Reload(War war)
    {
        var read = WarDocument.Read(Json(war), Shipped, 0);
        read.Problem.Should().BeNull();
        return read.War;
    }
}
