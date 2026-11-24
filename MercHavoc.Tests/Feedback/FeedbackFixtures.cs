using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Feedback;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Reputations;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Tests.Feedback;

/// <summary>
///     Feedback of an outfit with two units, one damaged and in work, stock, five settled contracts and a mission being
///     played; <see cref="Hostile" /> has a hostile string wherever content or the game supplies text.
/// </summary>
internal static class FeedbackFixtures
{
    public static readonly DateTime Written = new(2026, 11, 24, 21, 3, 12);

    private static readonly Dictionary<string, string> ItemNames = new() { ["car-guid"] = "Scout Car", ["gun-guid"] = "MG7", ["plate-guid"] = "Plating" };

    public static FeedbackInput Input(string text = "The radar never shows.", FeedbackOutfit? outfit = null) => new(
        FeedbackCategory.Bug, text, Written, Build(), outfit, item => ItemNames.TryGetValue(item, out var name) ? name : item, ["jdoe", "DESKTOP-42"]);

    public static FeedbackBuild Build(params DisabledFeature[] disabled) => new("0.5.3", "0.4.1.0", "abc123", 40, disabled,
        [new ReportedPlugin("a.one", "One", "1.0.0", true, [])]);

    public static FeedbackOutfit Outfit(FeedbackMission? mission = null)
    {
        var company = Company();
        return new FeedbackOutfit("Dust Devils", company, Book(mission?.Contract), mission);
    }

    public static FeedbackMission Mission()
    {
        var contract = ContractFixtures.Contract(600) with { Turned = true };
        return new FeedbackMission(contract, new MissionSnapshot
        {
            Time = 125.4, Group = 1, Enemies = 4, ForceFielded = 9, ForceLiving = 4, ForceDestroyed = 5, HealthPercent = 62.5, SquadmatesAlive = 1,
            Objectives = [new ObjectiveStatus("Obj_Radar", true, ObjectiveProgress.Completed), new ObjectiveStatus("Obj_SAM", false, ObjectiveProgress.Active)]
        }, null, 474.6, 5, 1, [2], ["force respawn 'Patrol' #3"]);
    }

    /// <summary>An outfit and a build with <paramref name="hostile" /> in every text the player didn't write, as ids, names and the rest.</summary>
    public static FeedbackInput Hostile(string hostile)
    {
        var unit = new UnitInstance(1, "Creaker", hostile, 0.5,
            new UnitLoadout([new WeaponFit(0, hostile)], [new ModuleFit(0, 0, hostile)], []),
            [new SectionCondition(hostile, 0.5, 1, [hostile], [0], [hostile])], false, hostile);
        var ledger = new Ledger([new LedgerEntry(CalendarDate.First, LedgerEntryKind.Founding, 500, hostile, hostile)]);
        var company = new Company(hostile, new CalendarDate(8), [unit], 2, new Stock([new GearStock(hostile, 1)]), ledger, new Timeline([]), null,
            new ChassisPieceStock([new ChassisPieceCount(new ChassisPiece(hostile, hostile), 1)]),
            new Debrief("c-0", hostile, hostile, ContractEnding.Completed, CalendarDate.First, 1, 1,
                [new UnitFate(1, "Creaker", UnitFateKind.Returned, [hostile], [hostile])], [hostile],
                [new Salvage(SalvageKind.Item, hostile)], [new Salvage(SalvageKind.Item, hostile)], 1, [0], true, 0, 0, new OppositionChange(hostile, hostile, -1)));
        var force = new ContractForce(hostile, hostile, false, [], [], new ForceOrigin(hostile, hostile, 1, 1, 1));
        var contract = new Contract("c-1", hostile, hostile, hostile, hostile, hostile, hostile, hostile, hostile, hostile,
            [new ContractObjective(hostile, hostile, true, null)], 3, new EnemyMix(hostile, 1, 1), null, 3, 7000, 500, 20, ContractStakes.None, hostile, force,
            null, hostile, false) { Vars = new Dictionary<string, string> { [hostile] = hostile } };
        var record = new ContractRecord("c-0", hostile, hostile, hostile, ContractEnding.Completed, 1, 1, 1, CalendarDate.First, 0, 0, new OppositionChange(hostile, hostile, -1));
        var rules = ReputationFixtures.Rules with { Factions = ReputationFixtures.Rules.Factions.Select(f => f with { Name = hostile }).ToList() };
        var reputation = new Reputation(rules, 5, new Dictionary<string, int> { [hostile] = 4 }, CalendarDate.First);
        var mission = new FeedbackMission(contract, new MissionSnapshot { Objectives = [new ObjectiveStatus(hostile, true, ObjectiveProgress.Active)] }, null, null, 0, 1, [], [hostile]);
        return Input("Mine") with
        {
            Build = new FeedbackBuild(hostile, hostile, hostile, 2, [new DisabledFeature(hostile, [hostile])],
                [new ReportedPlugin(hostile, hostile, hostile, true, [hostile]), new ReportedPlugin(null, hostile, hostile, false, [hostile, $"[{hostile} {hostile}] {hostile}"])]),
            Outfit = new FeedbackOutfit("Dust Devils", company, new ContractBook(7, [contract], contract, reputation, [record]), mission),
            Names = _ => hostile
        };
    }

    /// <summary>The data block of <paramref name="report" />, which is its only code block.</summary>
    public static JObject Data(string report)
    {
        var blocks = report.Split("```");
        blocks.Should().HaveCount(3);
        blocks[1].Should().StartWith("json\n");
        return JObject.Parse(blocks[1].Substring("json".Length));
    }

    private static Company Company()
    {
        var first = new UnitInstance(1, "Creaker", "car-guid", 0.55, new UnitLoadout([new WeaponFit(0, "gun-guid")],
            [new ModuleFit(0, 0, "plate-guid"), new ModuleFit(0, 1, "plate-guid")], []),
            [new SectionCondition("arm-left", 0.3, 0, [], [], []), new SectionCondition("arm-right", 0, 0, [], [], [])], false, "scout-car-h0");
        var second = new UnitInstance(2, "Rattler", "car-guid", 1, UnitLoadout.Empty);
        // Units 3 to 5 are gone: one of them sold.
        var ledger = new Ledger(
        [
            new LedgerEntry(CalendarDate.First, LedgerEntryKind.Founding, 13000, "Starting funds"),
            new LedgerEntry(new CalendarDate(4), LedgerEntryKind.Sale, 2450, "Sold 1x Plating"),
            new LedgerEntry(new CalendarDate(5), LedgerEntryKind.Sale, 9000, "Sold unit #3 Pothole (Scout Car, 80% condition)"),
            new LedgerEntry(new CalendarDate(6), LedgerEntryKind.Repair, -5400, "Repair of #2 Rattler: hull")
        ]);
        var job = new RepairJob(1, new CalendarDate(12), new CalendarDate(15), ["hull"]);
        var debrief = new Debrief("c-0", "Raid", "Planetary Militia", ContractEnding.UnitLost, new CalendarDate(11), 0, -2,
            [new UnitFate(1, "Creaker", UnitFateKind.Returned, [], []), new UnitFate(4, "Spare", UnitFateKind.Lost, ["gun-guid"], [])],
            ["Grunt", "Grunt", "Badger"], [], [new Salvage(SalvageKind.Item, "gun-guid")], 1, [], false);
        return new Company("sight-unseen", new CalendarDate(37), [first, second], 6, new Stock([new GearStock("gun-guid", 3)]), ledger, new Timeline([job]), null,
            new ChassisPieceStock([new ChassisPieceCount(new ChassisPiece("car-guid", "scout-car-h0"), 2)]), debrief, 987654321);
    }

    private static ContractBook Book(Contract? accepted)
    {
        ContractRecord Record(string id, ContractEnding ending, int day) =>
            new(id, "Raid", "militia", "Planetary Militia", ending, ending == ContractEnding.Completed ? 7000 : 0, ending == ContractEnding.Completed ? 3 : -2, 3, new CalendarDate(day));

        return new ContractBook(4242, [], accepted, ReputationFixtures.Reputation(8, 1, ("militia", 6)),
        [
            Record("c-4", ContractEnding.Completed, 3), Record("c-3", ContractEnding.Completed, 5), Record("c-2", ContractEnding.Withdrawn, 7),
            Record("c-1", ContractEnding.TimeLimitExpired, 9), Record("c-0", ContractEnding.UnitLost, 11)
        ]);
    }
}
