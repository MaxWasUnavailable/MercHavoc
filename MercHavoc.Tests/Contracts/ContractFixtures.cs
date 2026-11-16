using System.Collections.Generic;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Tests.Contracts;

/// <summary>Shared contract content: two employers, two HIVE factions and two templates on Industrial maps.</summary>
internal static class ContractFixtures
{
    public const string Json = """
        {
          "schemaVersion": 1,
          "boardSize": 4,
          "pay": { "perDifficulty": 1000, "bonusPerObjective": 500, "roundTo": 50, "salvageSharePercent": { "min": 10, "max": 30 } },
          "enemies": { "spawnModifierPerDifficulty": 0.1, "pointLimitModifierPerDifficulty": 0.05 },
          "factions": [
            { "id": "industrial", "name": "HIVE Industrial", "kind": "hive" },
            { "id": "haven", "name": "HIVE Haven", "enemyType": "EnemyTypeData_Haven", "kind": "hive" }
          ],
          "employers": [
            { "id": "militia", "name": "Planetary Militia", "kind": "military", "payMultiplier": 1.0, "standingGain": 3, "standingLoss": 2, "targets": ["industrial", "haven"] },
            { "id": "broker", "name": "HIVE broker", "kind": "broker", "payMultiplier": 1.5, "standingGain": 1, "standingLoss": 4, "targets": ["haven"] }
          ],
          "templates": [
            {
              "id": "gateway-raid", "name": "Gateway raid", "mission": "SD_DuneGateway", "region": "Open Dunes", "map": "Dune Gateway",
              "native": "industrial", "employers": ["militia", "broker"], "targets": ["industrial", "haven"],
              "objectives": [
                { "id": "Obj_Radar", "label": "Destroy Radar", "required": true },
                { "id": "Obj_SAM", "label": "Destroy SAM", "required": false },
                { "id": "Obj_Ships", "label": "Destroy Ship", "required": false },
                { "id": "Obj_Turrets", "label": "Destroy Turret", "required": true }
              ],
              "difficulty": { "min": 2, "max": 5 }, "days": 3, "timeLimitMinutes": { "min": 10, "max": 15 }, "basePay": 4000,
              "forces": ["haven-garrison", "industrial-waves", "industrial-patrol"]
            },
            {
              "id": "town-sweep", "name": "Town sweep", "mission": "CA_TownTurmoil", "region": "Canyons", "map": "Small Town",
              "native": "industrial", "employers": ["militia"], "targets": ["industrial"],
              "objectives": [
                { "id": "Obj_Elimination", "label": "Elimination", "required": true },
                { "id": "Obj_Cargo", "label": "Destroy Cargo", "required": false }
              ],
              "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 2000
            }
          ]
        }
        """;

    /// <summary><see cref="Json" /> with a third template whose required objective is one the game mode adds.</summary>
    public static readonly string WithObjectiveKinds = Json.Replace("\"templates\": [", """
        "templates": [
            {
              "id": "hold-the-town", "name": "Hold the town", "mission": "CA_TownTurmoil", "region": "Canyons", "map": "Small Town",
              "native": "industrial", "employers": ["militia"], "targets": ["industrial"],
              "objectives": [
                { "id": "Obj_Elimination", "label": "Elimination", "required": false },
                { "id": "hold", "kind": "survive", "label": "Hold out", "required": true, "seconds": 180 },
                { "id": "relay", "kind": "reach", "label": "Reach the relay", "required": false, "place": "sector:North", "radius": 40 }
              ],
              "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 2500
            },
        """);

    /// <summary>
    ///     <see cref="Json" /> with a third template, against Haven only, whose required objective destroys the targets of
    ///     its one force and which fields at most one squadmate.
    /// </summary>
    public static readonly string WithDestroy = Json.Replace("\"templates\": [", """
        "templates": [
            {
              "id": "foreman-hit", "name": "Foreman hit", "mission": "CA_TownTurmoil", "region": "Canyons", "map": "Small Town",
              "native": "industrial", "employers": ["broker"], "targets": ["haven"],
              "objectives": [
                { "id": "Obj_Radar", "label": "Destroy Radar", "required": false },
                { "id": "mark", "kind": "destroy", "label": "Assassinate the foreman", "required": true }
              ],
              "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 3000, "maxSquadmates": 1,
              "forces": ["haven-garrison"]
            },
        """);

    public static readonly UpkeepRates NoUpkeep = new(0, 0, new Dictionary<string, int>());

    public static ContractContent Content() => ContractFile.Parse(Json).Content!;

    public static Company Company(int funds = 10000) =>
        Core.Outfits.Company.Found(new StartingScenario("test", "Test", "", funds, [], []));

    public static Contract Contract(int? timeLimitSeconds = null) => new(
        "c-1", "gateway-raid", "Gateway raid", "militia", "Planetary Militia", "industrial", "HIVE Industrial",
        "SD_DuneGateway", "Open Dunes", "Dune Gateway",
        [new ContractObjective("Obj_Radar", "Destroy Radar", true), new ContractObjective("Obj_SAM", "Destroy SAM", false)],
        3, new EnemyMix(null, 1.2, 1.1), timeLimitSeconds, 3, 7000, 500, 20, 3, 2);
}
