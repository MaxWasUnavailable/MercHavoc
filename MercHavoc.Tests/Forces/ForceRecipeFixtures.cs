using System.IO;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Forces;
using MercHavoc.Tests.Contracts;

namespace MercHavoc.Tests.Forces;

/// <summary>
///     Shared force recipes for <see cref="ContractFixtures" />: a garrison with a chance heavy drop and a boss drop, a rarer
///     and better paid endless recipe for strikes, and a duel of a tagged squad.
/// </summary>
internal static class ForceRecipeFixtures
{
    public const string Json = """
        {
          "schemaVersion": 1,
          "budget": { "base": 70, "perDifficulty": 20 },
          "difficulty": [
            { "max": 2, "ceiling": 2, "mix": { "1": 80, "2": 20 } },
            { "max": 6, "ceiling": 3, "mix": { "1": 40, "2": 40, "3": 20 } },
            { "max": 10, "ceiling": 4, "mix": { "1": 20, "2": 40, "3": 40 } }
          ],
          "guardrails": { "maxLiving": 30, "maxStartUnits": 24, "maxFiringUnits": 10, "minStartUnits": 3, "maxStartSquads": 6, "maxPodCopies": 2 },
          "squadPatterns": [
            { "id": "patrol", "slots": [ { "role": "line" }, { "role": "line" }, { "role": ["scout", "swarm"], "optional": true } ] },
            { "id": "firebase", "slots": [ { "role": "fire-support" }, { "role": "line", "tier": "ceiling" } ] },
            { "id": "heavy", "slots": [ { "role": ["assault", "line"], "tier": "ceiling" } ] },
            { "id": "boss", "slots": [ { "role": "boss", "tier": 4 } ] },
            { "id": "duelist", "slots": [ { "role": ["line", "assault", "fire-support", "scout"] } ] },
            { "id": "duel-pair-pattern", "slots": [ { "role": ["line", "assault", "fire-support", "scout"] }, { "role": ["line", "assault", "fire-support", "scout"] } ] },
            { "id": "duel-four", "slots": [
              { "role": ["line", "assault", "fire-support", "scout"] }, { "role": ["line", "assault", "fire-support", "scout"] },
              { "role": ["line", "assault", "fire-support", "scout"] }, { "role": ["line", "assault", "fire-support", "scout"] } ] }
          ],
          "recipes": [
            {
              "id": "garrison", "label": "Garrison with reinforcements", "missionTypes": ["strike"], "weight": 3,
              "start": [ { "pattern": "patrol", "share": 0.6 }, { "pattern": ["firebase", "patrol"], "share": 0.4 } ],
              "reinforcements": [
                { "pattern": "heavy", "share": 0.4, "maxCopies": 1, "minDifficulty": 4, "chance": 0.5, "when": { "objectiveCompleted": "required" },
                  "at": "nearPlayer", "entry": "pod", "order": "hunt", "notice": "Heavy unit inbound." },
                { "pattern": "boss", "share": 1.0, "optional": true, "when": { "extractionAvailable": true }, "at": "nearExtraction", "entry": "pod" }
              ]
            },
            {
              "id": "endless-waves", "label": "Endless waves", "missionTypes": ["strike"], "payMultiplier": 1.5,
              "start": [ { "pattern": "patrol", "share": 0.5 } ],
              "reinforcements": [
                { "pattern": "patrol", "share": 0.25, "when": { "everySeconds": 120 }, "times": "forever", "at": "waveArea", "order": "reinforce" }
              ]
            },
            {
              "id": "duel", "label": "Duel", "missionTypes": ["duel"],
              "start": [ { "squadTag": "duel-2", "share": 1.0, "order": "hunt" } ]
            },
            {
              "id": "duel-1", "label": "Duel", "missionTypes": ["duel"], "startUnits": 1,
              "start": [ { "pattern": "duelist", "share": 1.0, "order": "hunt", "maxCopies": 1 } ]
            },
            {
              "id": "duel-2", "label": "Duel", "missionTypes": ["duel"], "startUnits": 2,
              "start": [ { "pattern": "duel-pair-pattern", "share": 1.0, "order": "hunt", "maxCopies": 1 } ]
            },
            {
              "id": "duel-4", "label": "Duel", "missionTypes": ["duel"], "startUnits": 4,
              "start": [ { "pattern": "duel-four", "share": 1.0, "order": "hunt", "maxCopies": 1 } ]
            }
          ]
        }
        """;

    /// <summary><see cref="Json" /> with an ambient strike recipe that keeps the map's own spawning, weighted above the others.</summary>
    public static readonly string WithAmbush = Json.Replace("\"recipes\": [", """
        "recipes": [
            {
              "id": "ambush", "label": "Ambush", "missionTypes": ["strike"], "weight": 20, "ambient": true,
              "reinforcements": [ { "pattern": "heavy", "share": 0.5, "maxCopies": 1, "when": { "extractionAvailable": true }, "at": "nearExtraction", "order": "hunt" } ]
            },
        """);

    /// <summary><see cref="Json" /> with a patrol sent at both hostility levels and a heavy unit at the kill squad's only.</summary>
    public static readonly string WithHostility = Json.Replace("\"recipes\": [", """
        "hostility": [
            { "levels": ["reinforcements", "kill-squad"], "pattern": "patrol", "share": 0.4, "maxCopies": 2, "when": { "afterSeconds": 90 }, "order": "assault", "notice": "Reinforcements inbound." },
            { "levels": ["kill-squad"], "pattern": "heavy", "share": 0.8, "maxCopies": 1, "when": { "afterSeconds": 150 }, "order": "hunt", "notice": "Kill squad inbound." }
          ],
          "recipes": [
        """);

    /// <summary>A recipe entry with a squad tagged <c>command</c> and a screen, and a wave tagged <c>late</c> once a required objective is done.</summary>
    public const string Hit = """
            {
              "id": "hit", "label": "Command squad", "missionTypes": [],
              "start": [
                { "pattern": "patrol", "share": 0.5, "maxCopies": 1, "tag": "command" },
                { "pattern": "patrol", "share": 0.5, "order": "patrol", "target": false }
              ],
              "reinforcements": [ { "pattern": "patrol", "share": 0.5, "when": { "objectiveCompleted": "required" }, "tag": "late", "order": "hunt" } ]
            },
        """;

    /// <summary>
    ///     <see cref="Json" /> with a recipe <c>column</c>: a convoy of three to five units of one kind, the first and third
    ///     tagged <c>marked</c> and the second <c>plain</c>, and its escorts.
    /// </summary>
    public static readonly string WithColumn = With(Json, """
            {
              "id": "column", "label": "Column", "missionTypes": [],
              "start": [
                { "pattern": "freight", "share": 0.7, "maxCopies": 1, "order": "convoy", "speed": 1.5, "target": false,
                  "column": "freight", "onContact": { "speed": 1.2, "split": {} } },
                { "pattern": "duel-pair-pattern", "share": 0.3, "order": "escort", "column": "freight", "onContact": { "hunt": 0.5 } }
              ]
            },
        """).Replace("\"squadPatterns\": [", """
        "squadPatterns": [
            { "id": "freight", "slots": [
              { "role": ["line", "swarm"], "tag": "marked" }, { "same": true, "tag": "plain" }, { "same": true, "tag": "marked" },
              { "same": true, "tag": "plain", "optional": true }, { "same": true, "tag": "marked", "optional": true } ] },
        """);

    /// <summary><see cref="WithColumn" /> with a reinforcement in its recipe.</summary>
    public static string WithWave(string reinforcement) =>
        WithColumn.Replace("\"label\": \"Column\", \"missionTypes\": [],", $"\"label\": \"Column\", \"missionTypes\": [], \"reinforcements\": [ {reinforcement} ],");

    /// <summary><see cref="Json" /> with <see cref="Hit" />.</summary>
    public static readonly string WithHit = With(Json, Hit);

    /// <summary><paramref name="json" /> with <paramref name="recipe" /> ahead of its recipes.</summary>
    public static string With(string json, string recipe) => json.Replace("\"recipes\": [", "\"recipes\": [\n" + recipe);

    public static ForceRecipeFile Parse(string json = Json, string contracts = ContractFixtures.Json) =>
        ForceRecipeFile.Parse(json, ContractFixtures.Parse(contracts).Content!);

    public static ForceRecipes Content() => Parse().Content!;

    /// <summary>The shipped force recipe file, or the one at <paramref name="path" />, read against <paramref name="contracts" />.</summary>
    public static ForceRecipeFile Shipped(ContractContent contracts, string? path = null) =>
        ForceRecipeFile.Parse(File.ReadAllText(path ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "force-recipes.json")), contracts);
}
