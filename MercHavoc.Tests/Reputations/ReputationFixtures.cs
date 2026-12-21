using System.IO;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Tests.Factions;

namespace MercHavoc.Tests.Reputations;

/// <summary>
///     Shared reputation content over the factions of <see cref="FactionFixtures.HumanFactions" />: the militia and the
///     raiders keep standing as opposition, and the raiders' recovers every 10 days. A failed defence costs more standing
///     than its gain, a failed duel less.
/// </summary>
internal static class ReputationFixtures
{
    public const string Json = """
        {
          "schemaVersion": 1,
          "notoriety": {
            "max": 30,
            "ceilings": [ { "from": 0, "difficulty": 2 }, { "from": 6, "difficulty": 3 }, { "from": 20, "difficulty": 5 } ],
            "stakes": [ { "completed": 4, "failed": 3 }, { "completed": 3, "failed": 4 }, { "completed": 2, "failed": 5 } ]
          },
          "standing": {
            "cap": 10,
            "marketPreview": 5,
            "marketAccess": 8,
            "failureFactors": { "defence": 1.5, "duel": 0.5 },
            "bands": [
              { "name": "Hunted", "from": -10, "offers": [0, 1], "pay": 0.5, "hostility": "kill-squad" },
              { "name": "Hostile", "from": -7, "offers": [1, 1], "hostility": "reinforcements" },
              { "name": "Neutral", "from": -4, "offers": [1] }
            ]
          },
          "easySlot": { "fromCeiling": 4, "belowCeiling": 3, "notoriety": { "completed": 1, "failed": 6 }, "maxStandingGain": 1 }
        }
        """;

    public static readonly ReputationRules Rules = Parse().Rules!;

    public static ReputationFile Parse(string json = Json) => ReputationFile.Parse(json, FactionFixtures.HumanFactions());

    /// <summary>The shipped reputation file, read with the shipped factions.</summary>
    public static ReputationFile Shipped() =>
        ReputationFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "reputation.json")), FactionFixtures.ShippedFactions());

    public static Reputation Reputation(int notoriety = 0, int recoveredDay = 1, params (string Faction, int Standing)[] standings) =>
        new(Rules, notoriety, standings.ToDictionary(s => s.Faction, s => s.Standing), new CalendarDate(recoveredDay));
}
