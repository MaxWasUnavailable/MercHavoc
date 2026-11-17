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
          "employment": { "payMultiplier": 1.0, "standingGain": 3, "standingLoss": 2 },
          "relations": { "industrial": "hostile", "haven": "hostile" }
        }
        """;

    public const string Broker = """
        {
          "schemaVersion": 1, "id": "broker", "name": "HIVE broker", "kind": "broker",
          "employment": { "payMultiplier": 1.5, "standingGain": 1, "standingLoss": 4 },
          "relations": { "haven": "hostile" }
        }
        """;

    public const string Raiders = """
        {
          "schemaVersion": 1, "id": "raiders", "name": "Scrap raiders", "kind": "raiders", "drawsModdedUnits": true,
          "relations": { "militia": "hostile" },
          "units": [
            { "id": "technical", "variant": "technical-b1", "tier": 1, "roles": ["line", "technical"], "threat": 10 },
            { "id": "scout-car", "variant": "scout-car-h2", "tier": 1, "roles": ["scout"], "threat": 8 },
            { "id": "badger", "variant": "badger-g2", "tier": 1, "roles": ["line"], "threat": 14 },
            { "id": "jackrabbit", "variant": "jackrabbit-r1", "tier": 2, "roles": ["fire-support"], "threat": 20 },
            { "id": "uhlan", "variant": "uhlan-r1", "tier": 2, "roles": ["line", "assault"], "threat": 24 },
            { "id": "buster", "variant": "buster-h1-line", "tier": 3, "roles": ["assault", "line"], "threat": 60, "minDifficulty": 4 }
          ]
        }
        """;

    /// <summary>The ids of the variants the raiders field.</summary>
    public static readonly IReadOnlyCollection<string> Variants = ["technical-b1", "scout-car-h2", "badger-g2", "jackrabbit-r1", "uhlan-r1", "buster-h1-line"];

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

    public static IReadOnlyList<Faction> HumanFactions(Func<string, string>? edit = null) => FactionFile.Parse(HumanFiles(edit), Variants).Factions!;

    /// <summary>The shipped faction files.</summary>
    public static IReadOnlyList<(string Source, string Json)> ShippedFiles() =>
        Directory.GetFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "factions"), "*.json")
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(path => (Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();
}
