using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Core.Factions;

namespace MercHavoc.Tests.Factions;

/// <summary>
///     Shared factions for <see cref="Contracts.ContractFixtures" />: two HIVE factions with small catalogues and two
///     employers, the militia hostile to both and the broker to Haven only. <see cref="HumanFiles" /> adds the raiders, a
///     human faction fielding variants, which the militia is hostile to.
/// </summary>
internal static class FactionFixtures
{
    public const string Industrial = """
        {
          "schemaVersion": 1, "id": "industrial", "name": "HIVE Industrial", "kind": "hive",
          "relations": { "militia": "hostile", "haven": "allied" },
          "units": [
            { "id": "lifter", "group": "Industrial_Defense_Lifter", "tier": 1, "roles": ["line"], "threat": 6 },
            { "id": "rivet", "group": "Industrial_Defense_Rivet", "tier": 1, "roles": ["line"], "threat": 11 },
            { "id": "swarf", "group": "Industrial_Attack_Swarf", "tier": 1, "roles": ["scout"], "threat": 7 },
            { "id": "workhands", "group": "Industrial_Defense_Workhand_Small", "units": 3, "tier": 1, "roles": ["swarm"], "threat": 24 },
            { "id": "lifter-rk", "group": "Industrial_Defense_Lifter-RK", "tier": 1, "roles": ["fire-support"], "threat": 8, "minDifficulty": 3 },
            { "id": "riot-group", "group": "Industrial_Reinforcement_RiotGroup", "units": 4, "tier": 2, "roles": ["line"], "threat": 39, "minDifficulty": 3 },
            { "id": "slagger", "group": "Industrial_Attack_Slagger", "tier": 3, "roles": ["assault"], "threat": 63, "minDifficulty": 3 },
            { "id": "bastion", "group": "Industrial_Defense_Bastion", "tier": 3, "roles": ["line"], "threat": 78, "minDifficulty": 3 },
            { "id": "scavenger", "group": "Industrial_Reinforcement_Scavenger", "tier": 4, "roles": ["boss"], "threat": 200, "minDifficulty": 7, "maxPerForce": 1 }
          ],
          "squads": [ { "id": "duel-pair", "tags": ["duel-2"], "units": ["slagger", "bastion", "lifter"] } ]
        }
        """;

    public const string Haven = """
        {
          "schemaVersion": 1, "id": "haven", "name": "HIVE Haven", "kind": "hive", "enemyType": "EnemyTypeData_Haven",
          "relations": { "militia": "hostile", "broker": "hostile" },
          "units": [
            { "id": "constable", "group": "Haven_Defense_Constable", "tier": 1, "roles": ["line"], "threat": 9 },
            { "id": "enforcer", "group": "Haven_Defense_Enforcer", "tier": 3, "roles": ["line"], "threat": 51 },
            { "id": "peacekeeper", "group": "Haven_Defense_Peacekeeper", "tier": 3, "roles": ["line"], "threat": 91, "minDifficulty": 7 }
          ]
        }
        """;

    public const string Militia = """
        {
          "schemaVersion": 1, "id": "militia", "name": "Planetary Militia", "kind": "military",
          "employment": { "payMultiplier": 1.0, "standingGain": 3 }, "opposition": { "standingLoss": 4 },
          "relations": { "industrial": "hostile", "haven": "hostile" }
        }
        """;

    public const string Broker = """
        {
          "schemaVersion": 1, "id": "broker", "name": "HIVE broker", "kind": "broker",
          "employment": { "payMultiplier": 1.5, "standingGain": 1 },
          "relations": { "haven": "hostile" }
        }
        """;

    public const string Raiders = """
        {
          "schemaVersion": 1, "id": "raiders", "name": "Scrap raiders", "kind": "raiders", "plural": true, "drawsModdedUnits": true, "vehicleDamage": 0.4,
          "opposition": { "standingLoss": 5, "failedStandingLoss": 1, "recoveryDays": 10 },
          "relations": { "militia": "hostile" },
          "units": [
            { "id": "technical", "variant": "technical-b1", "tier": 1, "roles": ["line", "technical"] },
            { "id": "scout-car", "variant": "scout-car-h2", "tier": 1, "roles": ["scout"] },
            { "id": "badger", "variant": "badger-g2", "tier": 1, "roles": ["line"] },
            { "id": "jackrabbit", "variant": "jackrabbit-r1", "tier": 2, "roles": ["fire-support"] },
            { "id": "uhlan", "variant": "uhlan-r1", "tier": 2, "roles": ["line", "assault"] },
            { "id": "buster", "variant": "buster-h1-line", "tier": 3, "roles": ["assault", "line"], "threat": 60, "minDifficulty": 4 }
          ]
        }
        """;

    /// <summary>The ids of the variants the raiders field.</summary>
    public static readonly IReadOnlyCollection<string> Variants = ["technical-b1", "scout-car-h2", "badger-g2", "jackrabbit-r1", "uhlan-r1", "buster-h1-line"];

    /// <summary>Market prices of the raiders' variants, which their threats come from; the Buster sets its own threat.</summary>
    public static readonly IReadOnlyDictionary<string, int> Prices = new Dictionary<string, int>
    {
        ["technical-b1"] = 30000, ["scout-car-h2"] = 24000, ["badger-g2"] = 42000, ["jackrabbit-r1"] = 60000, ["uhlan-r1"] = 72000
    };

    /// <summary>
    ///     The market prices of the variants the shipped factions field, as the game's market sells them; variants the
    ///     market doesn't sell have none.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> ShippedPrices = new Dictionary<string, int>
    {
        ["tt-boom-b0"] = 8500, ["tuv-r0"] = 9500, ["scout-car-h0"] = 14500, ["technical-r0"] = 21000, ["tt-boom-b1"] = 22350, ["badger-pm-r0"] = 24000,
        ["tuv-r1"] = 24450, ["scout-car-e4"] = 25000, ["scout-car-s1"] = 25750, ["scout-car-h2"] = 28800, ["badger-e4"] = 31000, ["tt-boom-r2"] = 35300,
        ["technical-c4"] = 35850, ["badger-g2"] = 38000, ["technical-b1"] = 39550, ["tuv-r2"] = 40850, ["badger-b1"] = 41000, ["badger-pm-b2"] = 41850,
        ["technical-r2"] = 62050, ["badger-pm-r1"] = 47700, ["cs-gunner-b1"] = 49300, ["technical-e3"] = 66150, ["badger-pm-e3"] = 52000,
        ["c-truck-g1"] = 52100, ["c-truck-b4"] = 51300, ["c-truck-r5"] = 49200, ["raider-lt-k3"] = 53800, ["cs-gunner-e2"] = 54100, ["badger-r3"] = 56700, ["badger-pm-s4"] = 66050, ["c-truck-k3"] = 68050,
        ["raider-lt-b1"] = 68200, ["c-truck-g2"] = 70950, ["hev-e-s1"] = 82300, ["ht-e28-e1"] = 88800, ["uhlan-r1"] = 92900, ["raider-lt-b2"] = 96350,
        ["ht-e28-b2"] = 96650, ["ht-e28-l3"] = 101600, ["uhlan-bl-b1"] = 104700, ["jackrabbit-r1"] = 109200, ["uhlan-r2"] = 109500, ["hev-e-s3"] = 110750,
        ["jackrabbit-q3"] = 123200, ["uhlan-bl-k3"] = 124900, ["jackrabbit-r2"] = 125050, ["mr-riggs-b1"] = 142400, ["lancer-b1"] = 145700,
        ["photon-e1"] = 147350, ["mathilde-h-t1"] = 151650, ["mathilde-t1"] = 156400, ["mr-riggs-b3"] = 180700, ["arachne-e1"] = 161350,
        ["mathilde-h-r2"] = 191800, ["mathilde-e3"] = 172100, ["l1a1-b1"] = 172600, ["ht-c32-e1"] = 172600, ["wojtech-r1"] = 177450, ["falcon-e1"] = 181100,
        ["l1a1-b2"] = 195300, ["lancer-b2"] = 189600, ["buster-h1-overwatch"] = 197800, ["arachne-p2"] = 203100, ["wojtech-b3"] = 203800,
        ["arachne-l3"] = 205350, ["mathilde-t2"] = 207650, ["ht-c32-p2"] = 213400, ["falcon-s3"] = 221500, ["photon-e2"] = 272250, ["buster-h1-x"] = 235900,
        ["fury-g1"] = 262500, ["fury-g2"] = 313250, ["goblin-e1"] = 326600, ["conqueror-hbt-s4"] = 420300, ["valkyr-e1"] = 447450, ["marauder-h1"] = 492350,
        ["ht-e28-d4"] = 119600, ["hev-e-l4"] = 135800, ["ht-c32-d4"] = 223100, ["photon-d4"] = 226500, ["valkyr-d4"] = 544600,
        ["mathilde-h-r4"] = 166500, ["mathilde-h-b5"] = 162500, ["mathilde-t4"] = 190300,
        ["fury-x4"] = 302000, ["rex-r4"] = 379900,
        ["uhlan-bl-a3"] = 97100, ["fury-a5"] = 308550,
        ["lancer-k4"] = 173600, ["mr-riggs-k4"] = 186850
    };

    public static IReadOnlyList<(string Source, string Json)> Files(Func<string, string>? edit = null) =>
        new[] { ("industrial.json", Industrial), ("haven.json", Haven), ("militia.json", Militia), ("broker.json", Broker) }
            .Select(f => (f.Item1, edit == null ? f.Item2 : edit(f.Item2)))
            .ToList();

    public static IReadOnlyList<Faction> Factions(Func<string, string>? edit = null) => FactionFile.Parse(Files(edit)).Factions!;

    /// <summary><see cref="Files" /> with the raiders, and the militia hostile to them.</summary>
    public static IReadOnlyList<(string Source, string Json)> HumanFiles(Func<string, string>? edit = null) =>
        Files(edit)
            .Select(f => f.Source == "militia.json" ? (f.Source, f.Json.Replace("\"haven\": \"hostile\" }", "\"haven\": \"hostile\", \"raiders\": \"hostile\" }")) : f)
            .Append(("raiders.json", edit == null ? Raiders : edit(Raiders)))
            .ToList();

    /// <summary>The factions of <see cref="HumanFiles" />, fielded with every variant spawnable at <see cref="Prices" />.</summary>
    public static IReadOnlyList<Faction> HumanFactions(Func<string, string>? edit = null) =>
        Fielded(FactionFile.Parse(HumanFiles(edit), Variants).Factions!, Prices);

    /// <summary>The shipped factions, fielded with every variant spawnable at <see cref="ShippedPrices" />.</summary>
    public static IReadOnlyList<Faction> ShippedFactions() => Fielded(FactionFile.Parse(ShippedFiles()).Factions!, ShippedPrices);

    /// <summary>Price lookup of <paramref name="prices" />.</summary>
    public static Func<string, int?> PriceOf(IReadOnlyDictionary<string, int> prices) => id => prices.TryGetValue(id, out var price) ? price : null;

    private static IReadOnlyList<Faction> Fielded(IEnumerable<Faction> factions, IReadOnlyDictionary<string, int> prices) =>
        factions.Select(f => f.Fielding(_ => true, PriceOf(prices), [], out _)).ToList();

    /// <summary>The shipped faction files.</summary>
    public static IReadOnlyList<(string Source, string Json)> ShippedFiles() => FilesIn(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "factions"));

    /// <summary>The faction files in <paramref name="directory" />, by name.</summary>
    public static IReadOnlyList<(string Source, string Json)> FilesIn(string directory) =>
        Directory.GetFiles(directory, "*.json")
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(path => (Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();
}
