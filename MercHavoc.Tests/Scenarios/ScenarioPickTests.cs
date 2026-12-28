using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using Newtonsoft.Json;
using static MercHavoc.Tests.Scenarios.TestContent;

namespace MercHavoc.Tests.Scenarios;

public class ScenarioPickTests
{
    private static readonly VariantBook Variants = new([
        new Variant("mech-g2", "Mech G-2", null, Mech, UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Rocket)] },
            [VariantAvailability.Scenarios]),
        new Variant("scout-p1", "Scout P-1", "Runabout", Scout, UnitLoadout.Empty, [VariantAvailability.Scenarios]),
        new Variant("mech-shop", "Mech S-1", null, Mech, UnitLoadout.Empty, [VariantAvailability.Market])
    ]);

    // A fixed mech, one of three units, and three of five stock options without repeats.
    private const string Picks = $$"""
        { "name": "Creaker", "chassis": "{{Mech}}" },
        { "pick": 1, "from": [
          "mech-g2",
          { "variant": "scout-p1", "weight": 3 },
          { "name": "Pothole", "chassis": "{{Scout}}", "condition": 0.5, "weapons": [ { "mount": 0, "item": "{{Gun}}" } ] }
        ] }
        """;

    private const string GearPicks = $$"""
        { "item": "{{Plate}}", "count": 1 },
        { "pick": 3, "from": [ "{{Gun}}", "{{Cannon}}", { "item": "{{Rocket}}", "count": 2 }, "{{Frame}}", { "item": "{{Bulkhead}}", "weight": 2 } ] }
        """;

    private static string File(string units = Picks, string gear = GearPicks) => $$"""
        { "schemaVersion": 1, "scenarios": [ { "id": "lot", "name": "Lot", "startingFunds": 1000,
          "units": [ {{units}} ],
          "gear": [ {{gear}} ] } ] }
        """;

    private static StartingScenario Parsed(string units = Picks, string gear = GearPicks)
    {
        var file = ScenarioFile.Parse(File(units, gear));
        file.Errors.Should().BeEmpty();
        return file.Scenarios.Single();
    }

    private static string[] Errors(string units = Picks, string gear = GearPicks) => ScenarioFile.Parse(File(units, gear)).Errors.ToArray();

    [Test]
    public void Parse_ReadsPicksNextToFixedEntries()
    {
        var scenario = Parsed();

        scenario.HasPicks.Should().BeTrue();
        scenario.Units.Select(entry => entry.IsFixed).Should().Equal(true, false);
        var pick = scenario.Units[1];
        pick.Should().BeEquivalentTo(new { Count = 1, Repeats = false });
        pick.Options.Select(o => (o.Value.Variant, o.Value.Name, o.Weight)).Should().Equal(("mech-g2", "", 1), ("scout-p1", "", 3), (null, "Pothole", 1));
        pick.Options[2].Value.Weapons.Should().Equal(new WeaponFit(0, Gun));
        scenario.Gear[1].Options.Select(o => (o.Value, o.Weight)).Should().Equal(
            (new GearStock(Gun, 1), 1), (new GearStock(Cannon, 1), 1), (new GearStock(Rocket, 2), 1), (new GearStock(Frame, 1), 1),
            (new GearStock(Bulkhead, 1), 2));
        scenario.Validate(Catalog, Variants).Should().BeEmpty();
    }

    [Test]
    public void Parse_RefusesAPickOfMoreOptionsThanItHasUnlessItRepeats()
    {
        var gear = $$"""{ "pick": 3, "from": [ "{{Gun}}", "{{Cannon}}" ] }""";

        Errors(gear: gear).Should().Equal("Scenario 'lot', gear pick #1: drawing 3 without repeats needs at least 3 options; from has 2");
        Parsed(gear: gear.Replace("\"pick\": 3", "\"pick\": 3, \"repeats\": true")).Gear[0].Repeats.Should().BeTrue();
    }

    [Test]
    public void Parse_ReportsMalformedPicksAndOptions()
    {
        Errors($$"""
            { "pick": 0, "from": [ "mech-g2" ] },
            { "pick": 1, "from": [] },
            { "pick": 1, "from": [ { "variant": "mech-g2", "weight": 0 }, 7, { "chassis": "{{Mech}}" }, "" ] }
            """, $$"""{ "pick": 1, "from": [ { "item": "{{Gun}}", "count": 0 } ] }""").Should().BeEquivalentTo(
            "Scenario 'lot', unit pick #1: pick must be at least 1",
            "Scenario 'lot', unit pick #2: from has no options",
            "Scenario 'lot', unit pick #3, option #2: expected a variant id or a unit",
            "Scenario 'lot', unit pick #3, option #3: the name is missing; only a unit of a variant may leave it out",
            "Scenario 'lot', unit pick #3, option #4: the variant is blank",
            "Scenario 'lot', unit pick #3, option #1: weight must be at least 1",
            "Scenario 'lot', gear pick #1, option #1: an option needs an item and a count of at least 1");
        ScenarioFile.Parse(File("""{ "pick": 1, "from": [ "mech-g2" ], "name": "Stray" }""")).Errors.Should().ContainSingle()
            .Which.Should().StartWith("Scenario 'lot', unit pick #1: Could not find member 'name'");
    }

    [Test]
    public void Validate_ChecksEveryOptionLikeAFixedEntry()
    {
        var scenario = Parsed($$"""
            { "pick": 1, "from": [
              "no-such-variant",
              "mech-shop",
              { "name": "Misfit", "chassis": "{{Mech}}", "weapons": [ { "mount": 1, "item": "{{Rocket}}" } ] }
            ] }
            """, $$"""{ "pick": 2, "from": [ "no-such-item", "{{Mech}}", "mod:crate" ] }""");

        scenario.Validate(Catalog, Variants).Should().BeEquivalentTo(
            "Scenario 'lot', unit pick #1, option 'no-such-variant': unknown variant 'no-such-variant'",
            "Scenario 'lot', unit pick #1, option 'mech-shop': variant 'mech-shop' isn't available to scenarios",
            "Scenario 'lot', unit pick #1, option 'Misfit': weapon mount 1 takes Ballistic items, not 'rocket-guid' (Rocket)",
            "Scenario 'lot', gear pick #1: unknown item 'no-such-item'",
            $"Scenario 'lot', gear pick #1: '{Mech}' is a chassis, not gear",
            "Scenario 'lot', gear pick #1: 'mod:crate' is a mod item; stock can't name mod items");
    }

    [Test]
    public void Check_LeavesOutAnOptionOfAMissingModAndHidesAPickThatCantBeDrawn()
    {
        const string modded = """{ "name": "Jackal", "chassis": "mod:jackal", "requires": ["mod:jackal"] }""";
        var spare = Parsed($$"""{ "pick": 1, "from": [ "mech-g2", {{modded}} ] }""");
        var short_ = Parsed($$"""{ "pick": 2, "from": [ "mech-g2", {{modded}} ] }""");

        var check = spare.Check(Catalog, Variants);
        check.Offered.Should().BeTrue();
        check.Errors.Should().BeEmpty();
        check.Skipped.Should().Equal("Scenario 'lot', unit pick #1, option 'Jackal': requires mod:jackal, which isn't installed");
        spare.Resolve(Catalog, Variants).Units[0].Options.Should().ContainSingle().Which.Value.Variant.Should().Be("mech-g2");
        short_.Check(Catalog, Variants).Unavailable.Should().Equal(
            "Scenario 'lot', unit pick #1: 1 of its 2 options are installed, too few to draw 2");
    }

    [Test]
    public void Roll_GivesTheSameStartForTheSameSeed()
    {
        var scenario = Parsed().Resolve(Catalog, Variants);

        var roll = scenario.Roll(42);

        roll.Should().BeEquivalentTo(scenario.Roll(42));
        roll.Seed.Should().Be(42);
        roll.Units.Should().HaveCount(2);
        roll.Units[0].Name.Should().Be("Creaker");
        roll.PickedUnits.Should().Equal(roll.Units[1]);
        roll.Gear.Should().HaveCount(4).And.StartWith(new GearStock(Plate, 1));
        roll.PickedGear.Should().Equal(roll.Gear.Skip(1)).And.OnlyHaveUniqueItems();
    }

    [Test]
    public void Roll_VariesWithTheSeedWithinTheOptionsAndTheirWeights()
    {
        var scenario = Parsed().Resolve(Catalog, Variants);

        var rolls = Enumerable.Range(1, 400).Select(seed => scenario.Roll(seed)).ToList();

        var units = rolls.Select(roll => roll.PickedUnits.Single().Name).ToList();
        units.Distinct().Should().BeEquivalentTo("Mech G-2", "Scout P-1 \"Runabout\"", "Pothole");
        units.Count(name => name == "Scout P-1 \"Runabout\"").Should().BeInRange(180, 300, "a weight of 3 among 5 draws about 60%");
        rolls.SelectMany(roll => roll.PickedGear).Select(g => g.Item).Distinct().Should().BeEquivalentTo(Gun, Cannon, Rocket, Frame, Bulkhead);
        rolls.Should().OnlyContain(roll => roll.PickedGear.Select(g => g.Item).Distinct().Count() == 3);
    }

    [Test]
    public void Parse_ReadsFoundingPilots()
    {
        var file = ScenarioFile.Parse(Pilots("""{ "gunnery": 3 }"""));

        file.Errors.Should().BeEmpty();
        file.Scenarios.Single().Pilots.Should().Equal(new PilotSkills(3, 1, 1));
        ScenarioFile.Parse(Pilots("""{ "gunnery": 5 }""")).Errors.Should().Equal("Scenario 'lot', pilot #1: gunnery, piloting and tactics must be from 1 to 4");
    }

    private static string Pilots(string pilots) => File().Replace("\"gear\": [", $"\"pilots\": [ {pilots} ], \"gear\": [");

    private static string Damaged(string damaged) => File().Replace("\"gear\": [", $"\"damaged\": [ {damaged} ], \"gear\": [");

    [Test]
    public void DamagedSections_AreFixedOrDrawn_AfterTheUnitsAndGear()
    {
        var file = ScenarioFile.Parse(Damaged("""  "comms", { "pick": 2, "from": [ "catapults", "engineering", "sensors" ] }  """));

        file.Errors.Should().BeEmpty();
        var scenario = file.Scenarios.Single().Resolve(Catalog, Variants);
        scenario.Damaged.Select(entry => entry.IsFixed).Should().Equal(true, false);
        var rolls = Enumerable.Range(1, 100).Select(seed => scenario.Roll(seed)).ToList();
        rolls.Should().OnlyContain(roll => roll.Damaged.Count == 3 && roll.Damaged[0] == "comms" && roll.Damaged.Distinct().Count() == 3);
        rolls.SelectMany(roll => roll.PickedDamaged).Distinct().Should().BeEquivalentTo("catapults", "engineering", "sensors");
        rolls[41].Gear.Should().Equal(Parsed().Resolve(Catalog, Variants).Roll(42).Gear, "the sections are drawn last");
        Parsed().Damaged.Should().BeEmpty();
        (Parsed() with { Units = [], Gear = [], Damaged = [new ScenarioPick<string>(1, [new("comms"), new("sensors")])] }).HasPicks.Should().BeTrue();
    }

    [TestCase("\"kitchen\"", "Scenario 'lot', damaged #1: there is no section 'kitchen'; expected one of catapults, engineering, artillery, sensors, comms")]
    [TestCase("7", "Scenario 'lot', damaged #1: there is no section '7'; expected one of catapults, engineering, artillery, sensors, comms")]
    [TestCase("""{ "pick": 1, "from": [ "comms", "kitchen" ] }""",
        "Scenario 'lot', damaged pick #1, option #2: there is no section 'kitchen'; expected one of catapults, engineering, artillery, sensors, comms")]
    [TestCase("""{ "pick": 3, "from": [ "comms", "sensors" ] }""", "Scenario 'lot', damaged pick #1: drawing 3 without repeats needs at least 3 options; from has 2")]
    [TestCase("""{ "pick": 1, "from": [ "comms", "sensors" ], "repeats": true }""", "Scenario 'lot', damaged pick #1: a section can't be drawn twice; leave out repeats")]
    [TestCase("""  "comms", { "pick": 1, "from": [ "comms", "sensors" ] }  """, "Scenario 'lot': the damaged section 'comms' is named twice")]
    public void Parse_ReportsProblemsOfDamagedSections(string damaged, string error)
    {
        var file = ScenarioFile.Parse(Damaged(damaged));

        file.Scenarios.Should().BeEmpty();
        file.Errors.Should().Equal(error);
    }

    [Test]
    public void Found_DrawsTheStartFromTheSeedAndKeepsIt()
    {
        var scenario = Parsed().Resolve(Catalog, Variants);

        var company = Company.Found(scenario, BaseFixtures.Catalog, 7);

        var roll = scenario.Roll(7);
        company.FoundingSeed.Should().Be(7);
        company.Units.Select(unit => (unit.Id, unit.Name, unit.Variant)).Should().Equal(roll.Units.Select((u, i) => (i + 1, u.Name, u.Variant)));
        company.Stock.Items.Should().BeEquivalentTo(roll.Gear);
        CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), BaseFixtures.Catalog).Company!.FoundingSeed.Should().Be(7);
    }
}
