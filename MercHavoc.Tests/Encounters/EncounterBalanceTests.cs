using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Worlds;

namespace MercHavoc.Tests.Encounters;

/// <summary>What the shipped encounters are worth to four outfits that each pick what suits them best, and where they come up.</summary>
public class EncounterBalanceTests
{
    // The most an encounter is worth either way, and all of them together on average.
    private const double Most = 2000;
    private const double MostOnAverage = 300;

    // In Scrip. A new outfit earns about 59,600 in its first 60 days, so a day is worth about 1,000 (docs/plan/17-strategic-map.md,
    // Simulated). A full hull costs 9,000 to repair (economy.json). Four standing are about a contract's worth, held against
    // the day it takes; an offer is half a day saved, and a segment of a front some of the extra pay in its sector.
    private const double Day = 1000;
    private const double Hull = 9000;
    private const double Standing = 200;
    private const double Offer = 500;
    private const double Front = 300;

    // What the market pays for the items encounters bring (market.json).
    private static readonly IReadOnlyDictionary<string, double> SellPrices = new Dictionary<string, double>
    {
        ["b6583316-5def-4a66-820a-3666f0d4ed30"] = 750, // MG7
        ["1efc4bb9-aad0-4d04-b08c-d25e46d5f552"] = 1300, // HMG
        ["b9094303-44af-4fbf-a6c3-c46a0513f643"] = 1850, // Rocket Pod
        ["a826eed2-5e1d-452d-a52e-3665de482e53"] = 1500 // Improvised Armor
    };

    // How much more or less than the plain values an outfit cares for each thing.
    private sealed record Player(string Name, double Scrip = 1, double Day = 1, double Hull = 1, double Standing = 1, bool Damaged = false, bool Broke = false);

    private static readonly Player[] Players =
    [
        new("short of Scrip", Scrip: 2, Broke: true),
        new("damaged", Day: 0.3, Hull: 2, Damaged: true),
        new("in a hurry", Day: 2.5),
        new("in good standing", Standing: 2.5)
    ];

    private static readonly Player Plain = new("plain");

    private static IEnumerable<Encounter> Shipped() => EncounterFileTests.Shipped().Content.Encounters;

    private static double Worth(EncounterEffect effect, Player player, bool damaged) => effect switch
    {
        DaysEffect days => -days.Days * Day * player.Day,
        ScripEffect scrip => scrip.Amount * player.Scrip,
        StockEffect stock => stock.Count * SellPrices[stock.Item] * player.Scrip,
        StandingEffect standing => standing.Change * Standing * player.Standing,
        RepairEffect repair => damaged ? repair.Hull * Hull * player.Hull : 0,
        DamageEffect damage => -damage.Hull * Hull * player.Hull,
        OfferEffect => Offer,
        FrontEffect front => front.ForHolder ? Front : -Front,
        _ => 0
    };

    private static double Worth(EncounterChoice choice, Player player, bool damaged) =>
        choice.Outcomes.Sum(o => o.Weight * o.Effects.Sum(e => Worth(e, player, damaged))) / choice.Outcomes.Sum(o => o.Weight);

    // A player short of Scrip has no choice that asks for some, and one without damage none that asks for damage.
    private static EncounterChoice Pick(Encounter encounter, Player player) => encounter.Choices
        .Where(c => !(player.Broke && c.When.Ranges.ContainsKey("scrip")) && (player.Damaged || !c.When.Values.ContainsKey("damaged")))
        .OrderByDescending(c => Worth(c, player, player.Damaged)).First();

    private static double Mean(Encounter encounter) => Players.Average(player => Worth(Pick(encounter, player), Plain, player.Damaged));

    [Test]
    public void Shipped_AreWorthAboutNothing()
    {
        var means = Shipped().ToDictionary(e => e.Id, Mean);
        foreach (var (id, mean) in means)
            TestContext.Out.WriteLine($"{id}: {mean:0}");

        means.Where(e => e.Value is < -Most or > Most).Should().BeEmpty();
        means.Values.Average().Should().BeInRange(-MostOnAverage, MostOnAverage);
    }

    [Test]
    public void Shipped_HaveNoChoiceThatSuitsEveryOutfit()
    {
        var picks = Shipped().ToDictionary(e => e.Id, e => Players.Select(player => Pick(e, player).Text).ToList());
        foreach (var (id, texts) in picks)
            TestContext.Out.WriteLine($"{id}: {string.Join(" | ", texts)}");

        picks.Where(e => e.Value.Distinct().Count() == 1).Select(e => e.Key).Should().BeEmpty();
    }

    [Test]
    public void Shipped_OutcomesAreOneOrTwoSentences() => Shipped().SelectMany(e => e.Choices).SelectMany(c => c.Outcomes).Select(o => o.Text)
        .Where(text => text.Split(". ").Length > 2).Should().BeEmpty();

    [Test]
    public void Shipped_EightReadAFlag_AndNoneThatNeedsOneSetsAnother()
    {
        var encounters = Shipped().ToList();

        encounters.Count.Should().BeInRange(20, 30);
        encounters.Count(e => e.Text.Select(t => t.When).Concat(e.Choices.Select(c => c.When)).Append(e.When).Any(w => w.Flags.Count > 0))
            .Should().BeGreaterThanOrEqualTo(8);
        encounters.Where(e => e.When.Flags.Count > 0)
            .SelectMany(e => e.Choices).SelectMany(c => c.Outcomes).SelectMany(o => o.Effects).OfType<FlagEffect>().Where(f => f.Set).Should().BeEmpty();
    }

    [Test]
    public void Shipped_ComeUpInEverySector_AtEveryMoment_AndOnTheWater_WithoutAFlag()
    {
        var world = WorldFixtures.Shipped();
        var numbers = ContractFixtures.Shipped().Content!.Factions.ToDictionary(f => KnownFacts.Standing(f.Id), _ => 0);
        var counts =
            (from sector in world.Sectors
            let state = world.Founding[sector.Id]
            from moment in new[] { EncounterMoment.Travel, EncounterMoment.Arrival, EncounterMoment.Waiting }
            from water in new[] { false, true }
            where !water || moment == EncounterMoment.Travel && world.Legs.Any(leg => leg.Water && leg.Joins(sector))
            let facts = new Facts(new Dictionary<string, IReadOnlyList<string>>
            {
                ["sector"] = [sector.Id], ["biome"] = [sector.Biome], ["holder"] = [state.Holder.Id], ["contested"] = [state.Contest != null ? "yes" : "no"],
                ["water"] = [water ? "yes" : "no"]
            }, numbers, [])
            select (Where: $"{sector.Id}, {moment}{(water ? " on the water" : "")}", Count: Shipped().Count(e => e.At.Contains(moment) && e.When.Matches(facts)))).ToList();
        foreach (var (where, count) in counts)
            TestContext.Out.WriteLine($"{where}: {count}");

        counts.Where(c => c.Count < 3).Select(c => c.Where).Should().BeEmpty();
    }

    [Test]
    public void Shipped_OnTheWater_AreTheCrossingsAndWhatHappensOnBoard()
    {
        var onTheRoad = Shipped().Where(e => e.At.Contains(EncounterMoment.Travel)).ToLookup(e => e.When.Values.TryGetValue("water", out var water) ? water.Single() : "both", e => e.Id);

        onTheRoad["yes"].Should().BeEquivalentTo("red-lamp", "grounded-ferry", "sea-cable", "fog-horn", "ice-poles");
        onTheRoad["both"].Should().BeEquivalentTo("frozen-crawler", "warm-crate", "three-drones");
    }
}
