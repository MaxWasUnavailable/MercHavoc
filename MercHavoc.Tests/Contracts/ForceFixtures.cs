using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Factions;

namespace MercHavoc.Tests.Contracts;

/// <summary>
///     Shared force content for <see cref="ContractFixtures" />: a finite Haven garrison with a reinforcement on the radar,
///     an endless Industrial force and an ambient one.
/// </summary>
internal static class ForceFixtures
{
    public const string Json = """
        {
          "schemaVersion": 1,
          "squads": [
            { "id": "haven-patrol", "faction": "haven", "groups": ["Haven_Defense_Constable"] },
            { "id": "haven-heavy", "faction": "haven", "groups": ["Haven_Reinforcement_Peacekeeper"] },
            { "id": "industrial-crew", "faction": "industrial", "groups": ["Industrial_Defense_Lifter", "Industrial_Defense_Rivet"] }
          ],
          "forces": [
            {
              "id": "haven-garrison",
              "start": [ { "squad": "haven-patrol", "count": { "min": 1, "max": 4 } } ],
              "reinforcements": [
                { "squad": "haven-heavy", "when": { "objectiveCompleted": "Obj_Radar" }, "at": "nearObjective:Obj_Radar", "order": "hunt", "notice": "Heavy unit inbound." },
                { "squad": "haven-patrol", "when": { "afterSeconds": 120 }, "delaySeconds": 5 }
              ]
            },
            {
              "id": "industrial-waves",
              "start": [ { "squad": "industrial-crew", "count": 2, "respawn": { "times": "forever", "delaySeconds": 30 } } ],
              "reinforcements": [ { "squad": "industrial-crew", "when": { "everySeconds": 90 }, "times": "forever", "at": "waveArea" } ]
            },
            {
              "id": "industrial-patrol",
              "ambient": true,
              "reinforcements": [ { "squad": "industrial-crew", "when": { "enemiesAtMost": 1 }, "times": 3 } ]
            }
          ]
        }
        """;

    public static ForceFile Parse(string json = Json, string contracts = ContractFixtures.Json) =>
        ForceFile.Parse(json, ContractFixtures.Parse(contracts).Content!, FactionFixtures.Variants);

    public static ForceContent Content() => Parse().Content!;

    public static ForceSpawn Spawn(ForceRespawn? respawn = null) =>
        new("haven-patrol", ["Haven_Defense_Constable"], 2, ForcePlacement.Sectors, ForceOrder.Defend, respawn, false, ForceEntry.Ground, null, 1);

    public static ContractForce Force(bool ambient = false, int? times = 1, ForceRespawn? respawn = null) =>
        new("haven-garrison", "haven", ambient, [Spawn(respawn)],
            [new ForceReinforcement(Spawn(), new ForceTrigger(ForceTriggerKind.EnemiesAtMost, 1), times, 0, null)], null);
}
