using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Contracts;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Worlds;

public class NewsTests
{
    private const string Outfit = "Kestrel Works";
    private const int Weeks = 60;

    private static readonly World World = WorldFixtures.Shipped();
    private static readonly NewsContent Shipped = ShippedContent();
    private static readonly string LongestOutfit = new('x', OutfitName.MaxLength);

    private const string Json = """
        {
          "schemaVersion": 1,
          "opened": ["{attacker} at {sector}", "{sector} {holder:holds|hold}"],
          "taken": ["{attacker} took {sector}", "{holder} left {sector}"],
          "held": ["{holder} kept {sector}", "{attacker} left {sector}"],
          "contract": ["{contract} done", "Work in {sector}", "{outfit} did {contract}"],
          "encounter": ["Walker seen in {sector}", "Shots in {sector}"],
          "quiet": ["Rain in {sector}", "Wind in {sector}", { "when": { "biome": "snow" }, "text": "Snow in {sector}" }]
        }
        """;

    [Test]
    public void Add_GivesTheSameNewsAfterEveryReload_CaughtUpLateAndForALostWar()
    {
        foreach (var seed in Enumerable.Range(0, 30))
        {
            var contracts = new List<(CalendarDate Day, FrontMove? Move, string Id)>();
            var war = War.New(World, seed);
            var news = News.None();
            for (var day = 1; day <= 1 + 7 * Weeks; day++)
            {
                var today = new CalendarDate(day);
                Tell(news, war.PassTo(today), seed);
                if (day % 9 == 5 || day % 56 == 1)
                {
                    var front = war.Sectors.FirstOrDefault(s => s.Contest != null);
                    contracts.Add((today, front == null ? null : new FrontMove(front.Sector.Id, front.Holder.Id, 1), $"c{day}"));
                    Tell(news, war.Push(today, contracts[^1].Move, contracts[^1].Id), seed);
                }

                (war, news) = Reload(war, news);
            }

            var late = War.New(World, seed);
            var lateNews = News.None();
            foreach (var (day, move, id) in contracts)
                Tell(lateNews, late.Push(day, move, id), seed);
            Tell(lateNews, late.PassTo(new CalendarDate(1 + 7 * Weeks)), seed);

            Stored(late, lateNews).Should().Be(Stored(war, news));
            news.Lines.Should().HaveCount(News.Kept).And.BeInDescendingOrder(line => line.Day.Day);
        }
    }

    [Test]
    public void Add_HasALineForEveryEventAndNoneTwiceInARow()
    {
        foreach (var seed in Enumerable.Range(0, 100))
        {
            var war = War.New(World, seed);
            var news = News.None();
            for (var week = 1; week <= Weeks; week++)
            {
                foreach (var happened in war.PassTo(new CalendarDate(1 + 7 * week)))
                {
                    var last = news.Used.TryGetValue(happened.Kind, out var used) ? used[0] : null;
                    Tell(news, [happened], seed);
                    news.Lines[0].Day.Should().Be(happened.Day);
                    news.Used[happened.Kind][0].Should().NotBe(last);
                }

                news.Lines[0].Day.Should().Be(new CalendarDate(1 + 7 * week), "every week has news");
                news.Lines.Take(News.Shown).Select(line => line.Text).Should().OnlyHaveUniqueItems();
            }
        }
    }

    [Test]
    public void Read_GivesTheFoundingDaysFrontsToTellForANewOrLostWar()
    {
        foreach (var json in new[] { null, "broken" })
        {
            var read = WarDocument.Read(json, World, 7);
            var news = read.News;
            Tell(news, read.Untold, 7);

            news.Lines.Should().OnlyContain(line => line.Day == CalendarDate.First);
            news.Lines.Select(line => line.Text).Should().OnlyHaveUniqueItems().And.HaveCount(read.War.Sectors.Count(s => s.Contest != null));
            news.Used.Keys.Should().Equal(WarEventKind.Opened);
            var kept = WarDocument.Read(Stored(read.War, news), World, 7);
            kept.Untold.Should().BeEmpty();
            kept.News.Lines.Should().Equal(news.Lines);
        }
    }

    [Test]
    public void Add_LeavesOutAQuietWeekWithNewsOfItsOwn()
    {
        var news = News.None();

        Tell(news, [Event(WarEventKind.Contract, 10), Event(WarEventKind.Quiet, 15)], 7);
        news.Lines.Should().ContainSingle();
        Tell(news, [Event(WarEventKind.Quiet, 22)], 7);
        news.Lines.Select(line => line.Day.Day).Should().Equal(22, 10);
    }

    [Test]
    public void Add_FillsInTheNamesAndPassesOverALineThatGetsTooLong()
    {
        var content = Parse(Json).Content!;
        var happened = Event(WarEventKind.Contract, 10);

        content.Choices(happened, Outfit, "Grain Stores").Select(c => c.Text).Should()
            .Equal("Grain Stores done", "Work in Open Dunes", "Kestrel Works did Grain Stores");
        content.Choices(happened, LongestOutfit, "Flight Recorder Recovery").Should().HaveCount(2);
        content.Choices(Event(WarEventKind.Opened, 8), Outfit, null).Select(c => c.Text).Should().Equal("Coalition at Open Dunes", "Open Dunes holds");
        content.Choices(Event(WarEventKind.Quiet, 8), Outfit, null).Should().HaveCount(2);
    }

    [TestCase("\"opened\": [", "\"opened\": [\"{contract}\", ", "line 3: opened[0] unknown placeholder {contract}")]
    [TestCase("\"Rain in {sector}\"", "\"{attacker} in {sector}\"", "quiet[0] unknown placeholder {attacker}")]
    [TestCase("{holder:holds|hold}", "{target:holds|hold}", "write {holder:singular|plural} or {attacker:singular|plural}")]
    [TestCase("\"biome\": \"snow\"", "\"biome\": \"moon\"", "'moon'")]
    [TestCase("\"biome\": \"snow\"", "\"attacker\": \"hive\"", "unknown condition 'attacker'")]
    [TestCase("\"biome\": \"snow\"", "\"difficulty\": { \"min\": 2 }", "unknown condition 'difficulty'")]
    [TestCase("\"{contract} done\", ", "", "contract needs 2 lines")]
    [TestCase("\"Wind in {sector}\"", "\"Rain in {sector}\"", "quiet has a line twice")]
    [TestCase("\"held\"", "\"kept\"", "kept")]
    public void Parse_ReportsWhatALineCantBe(string from, string to, string problem)
    {
        var file = Parse(Json.Replace(from, to));

        file.Content.Should().BeNull();
        file.Errors.Should().Contain(error => error.Contains(problem));
    }

    [Test]
    public void Shipped_FitsThePanelWithTheLongestNames()
    {
        var contracts = ContractFixtures.Shipped().Content!.Templates.Select(t => t.Name).ToList();
        foreach (var happened in Possible())
        foreach (var contract in happened.Kind == WarEventKind.Contract ? contracts : [""])
        {
            // Only a line with the outfit's name can be too long, and enough others are left.
            var usual = Shipped.Choices(happened, "x", contract).Select(c => c.Line).ToList();
            var longest = Shipped.Choices(happened, LongestOutfit, contract).Select(c => c.Line).ToList();
            usual.Except(longest).Should().OnlyContain(line => line.Text.Contains("{outfit}"));
            longest.Should().HaveCountGreaterThanOrEqualTo(3, happened.ToString());
        }
    }

    [Test]
    public void Shipped_ShowsEveryLineAsAPlainHeadline()
    {
        var shown = Possible().SelectMany(happened => Shipped.Choices(happened, Outfit, "Flight Recorder Recovery")).ToList();

        Shipped.Lines.Values.SelectMany(lines => lines).Except(shown.Select(c => c.Line)).Should().BeEmpty("every line fits some event");
        foreach (var text in shown.Select(c => c.Text).Distinct())
            text.Should().MatchRegex("^[A-Z][ -~]*[A-Za-z]$").And.NotContainAny(" - ", "  ", "{", "}");
    }

    // Every event the war can have: a home is only ever held by its holder and never attacked.
    private static IEnumerable<WarEvent> Possible() =>
        from sector in World.Sectors
        from holder in World.Holders
        where !sector.Home || sector.Holder == holder
        from happened in new[] { new WarEvent(WarEventKind.Quiet, CalendarDate.First, sector, holder, null) }.Concat(
            from attacker in World.Holders
            where !sector.Home && attacker.IsHostileTo(holder)
            from kind in new[] { WarEventKind.Opened, WarEventKind.Taken, WarEventKind.Held, WarEventKind.Contract, WarEventKind.Encounter }
            select new WarEvent(kind, CalendarDate.First, sector, holder, attacker))
        select happened;

    private static WarEvent Event(WarEventKind kind, int day)
    {
        var dunes = World.Sector("open-dunes")!;
        return new WarEvent(kind, new CalendarDate(day), dunes, dunes.Holder, kind == WarEventKind.Quiet ? null : dunes.Contest!.By);
    }

    private static void Tell(News news, IEnumerable<WarEvent> events, long seed)
    {
        foreach (var happened in events)
            news.Add(happened, Shipped, seed, Outfit, happened.ContractId == null ? "Grain Stores" : $"Job {happened.ContractId}");
    }

    private static string Stored(War war, News news) => JsonConvert.SerializeObject(WarDocument.From(war, news));

    private static (War War, News News) Reload(War war, News news)
    {
        var read = WarDocument.Read(Stored(war, news), World, 0);
        read.Problem.Should().BeNull();
        return (read.War, read.News);
    }

    private static NewsFile Parse(string json) => NewsFile.Parse(json, World);

    private static NewsContent ShippedContent()
    {
        var file = Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "news.json")));
        file.Errors.Should().BeEmpty();
        return file.Content!;
    }
}
