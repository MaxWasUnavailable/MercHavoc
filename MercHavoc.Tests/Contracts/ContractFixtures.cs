using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Maps;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Maps;
using MercHavoc.Tests.Worlds;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Tests.Contracts;

/// <summary>
///     Shared contract content: two templates on Industrial maps, against the factions of <see cref="FactionFixtures" />. The
///     JSON holds the settings and the templates together; <see cref="Parse" /> reads them as the two files they are.
/// </summary>
internal static class ContractFixtures
{
    public const string Json = """
        {
          "schemaVersion": 4,
          "board": { "rings": [{ "offers": 4 }], "renewDays": 7 },
          "pay": { "perDifficulty": 1000, "bonusPerObjective": 500, "roundTo": 50, "salvageSharePercent": { "min": 10, "max": 30 } },
          "enemies": { "spawnModifierPerDifficulty": 0.1, "pointLimitModifierPerDifficulty": 0.05 },
          "templates": [
            {
              "id": "gateway-raid", "name": "Gateway raid", "mission": "SD_DuneGateway", "map": "Dune Gateway", "type": "strike",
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
              "id": "town-sweep", "name": "Town sweep", "mission": "CA_TownTurmoil", "map": "Small Town", "type": "strike",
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
              "id": "hold-the-town", "name": "Hold the town", "mission": "CA_TownTurmoil", "map": "Small Town", "type": "defence",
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
              "id": "foreman-hit", "name": "Foreman hit", "mission": "CA_TownTurmoil", "map": "Small Town", "type": "assassination",
              "native": "industrial", "employers": ["broker"], "targets": ["haven"],
              "objectives": [
                { "id": "Obj_Radar", "label": "Destroy Radar", "required": false },
                { "id": "mark", "kind": "destroy", "label": "Assassinate the foreman", "required": true }
              ],
              "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 3000, "maxSquadmates": 1,
              "forces": ["haven-garrison"]
            },
        """);

    /// <summary><see cref="Json" /> with a third template on the layout of <see cref="MapFixtures" />.</summary>
    public static readonly string OnLayout = Json.Replace("\"templates\": [", """
        "templates": [
            {
              "id": "quarry-hold", "name": "Quarry hold", "mission": "CA_TownTurmoil", "layout": "quarry", "type": "defence",
              "native": "industrial", "employers": ["militia"], "targets": ["industrial"],
              "objectives": [
                { "id": "Obj_Cargo", "label": "Destroy Cargo", "required": false },
                { "id": "hold", "kind": "protect", "label": "Hold the pit", "required": true, "sites": 2, "until": 180, "place": "sector:Sector_Pit" }
              ],
              "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 2500
            },
        """);

    /// <summary>
    ///     <see cref="Json" /> with a third template, posted by the militia against the raiders of
    ///     <see cref="FactionFixtures.HumanFiles" /> or HIVE Industrial; parse it with <see cref="FactionFixtures.HumanFactions" />.
    /// </summary>
    public static readonly string WithRaiders = Json.Replace("\"templates\": [", """
        "templates": [
            {
              "id": "raider-sweep", "name": "Raider sweep", "mission": "CA_TownTurmoil", "map": "Small Town", "type": "strike",
              "native": "industrial", "employers": ["militia"], "targets": ["raiders", "industrial"],
              "objectives": [ { "id": "Obj_Elimination", "label": "Elimination", "required": true } ],
              "difficulty": { "min": 1, "max": 5 }, "days": 2, "basePay": 2500
            },
        """);

    /// <summary>
    ///     <see cref="Json" /> with a duel template for each of the fixture recipes <c>duel-1</c> and <c>duel-2</c>, against
    ///     both HIVE factions.
    /// </summary>
    public static readonly string WithDuels = Json.Replace("\"templates\": [", """
        "templates": [
            {
              "id": "arena-1v1", "name": "Arena 1v1", "mission": "CA_TownTurmoil", "map": "Small Town", "type": "duel", "recipe": "duel-1",
              "native": "industrial", "employers": ["militia", "broker"], "targets": ["industrial", "haven"],
              "objectives": [ { "id": "Obj_Elimination", "label": "Elimination", "required": true } ],
              "difficulty": { "min": 1, "max": 5 }, "days": 1, "basePay": 2000, "maxSquadmates": 0
            },
            {
              "id": "arena-2v2", "name": "Arena 2v2", "mission": "CA_TownTurmoil", "map": "Small Town", "type": "duel", "recipe": "duel-2",
              "native": "industrial", "employers": ["militia"], "targets": ["industrial"],
              "objectives": [ { "id": "Obj_Elimination", "label": "Elimination", "required": true } ],
              "difficulty": { "min": 1, "max": 5 }, "days": 1, "basePay": 3000, "maxSquadmates": 1
            },
        """);

    /// <summary>
    ///     <see cref="Json" /> with a third template, posted by the broker against Haven, with vars and a briefing of its own
    ///     and an objective label that uses them.
    /// </summary>
    public static readonly string WithBriefing = Json.Replace("\"templates\": [", """
        "templates": [
            {
              "id": "town-drop", "name": "Town drop", "mission": "CA_TownTurmoil", "map": "Small Town", "type": "recovery",
              "native": "industrial", "employers": ["broker"], "targets": ["haven", "industrial"],
              "vars": { "goods": ["fuel drums", "shell crates", "engine blocks"], "clerk": "@clerks", "gate": "north gate" },
              "objectives": [
                { "id": "goods", "kind": "recover", "label": "Find the {goods}", "deliverLabel": "Take the {goods} to the {gate}", "required": true, "place": "sectors" }
              ],
              "difficulty": { "min": 1, "max": 5 }, "days": 2, "basePay": 2500,
              "briefing": [
                "{target} {target:keeps|keep} {goods} at {map}.",
                { "when": { "target": "haven" }, "text": "Ask for {clerk} at {map}." }
              ]
            },
        """);

    public static readonly UpkeepRates NoUpkeep = new(0, 0, new Dictionary<string, int>());

    /// <summary>The word lists <see cref="Parse" /> reads templates with.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Words =
        new Dictionary<string, IReadOnlyList<string>> { ["clerks"] = ["Ruis", "Temme", "Vann"] };

    public static ContractFile Parse(string json = Json, IReadOnlyList<Faction>? factions = null, MapLayout? layout = null)
    {
        var settings = JObject.Parse(json);
        var templates = new JObject { ["schemaVersion"] = ContractFile.TemplatesSchemaVersion, ["templates"] = settings["templates"] };
        settings.Remove("templates");
        return ContractFile.Parse(("contracts.json", settings.ToString()), [("templates.json", templates.ToString())], factions ?? FactionFixtures.Factions(), Words,
            [layout ?? MapFixtures.Layout()], WorldFixtures.World());
    }

    public static ContractContent Content()
    {
        var file = Parse();
        file.Errors.Should().BeEmpty();
        return file.Content!;
    }

    /// <summary>The shipped contract content, read against the shipped factions; a problem in it fails the test.</summary>
    public static ContractFile Shipped()
    {
        var words = WordFile.Parse(File.ReadAllText(ContentPath("words.json")));
        words.Errors.Should().BeEmpty();
        var file = ContractFile.Parse(("contracts.json", File.ReadAllText(ContentPath("contracts.json"))), FactionFixtures.FilesIn(ContentPath("contracts")),
            FactionFixtures.ShippedFactions(), words.Lists, MapFixtures.Shipped().Layouts, WorldFixtures.Shipped());
        file.Errors.Should().BeEmpty();
        return file;
    }

    /// <summary>The templates of the array <paramref name="templates" />, with the shipped settings, factions, maps and world.</summary>
    public static ContractFile OnShippedMaps(string templates) =>
        ContractFile.Parse(("contracts.json", File.ReadAllText(ContentPath("contracts.json"))),
            [("templates.json", $"{{ \"schemaVersion\": {ContractFile.TemplatesSchemaVersion}, \"templates\": {templates} }}")],
            FactionFixtures.ShippedFactions(), Words, MapFixtures.Shipped().Layouts, WorldFixtures.Shipped());

    private static string ContentPath(string name) => Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", name);

    public static Company Company(int funds = 10000) =>
        Core.Outfits.Company.Found(new StartingScenario("test", "Test", "", funds, [], []), BaseFixtures.Catalog);

    public static Contract Contract(int? timeLimitSeconds = null) => new(
        "c-1", "gateway-raid", "Gateway raid", "militia", "Planetary Militia", "industrial", "HIVE Industrial",
        "SD_DuneGateway", "Open Dunes", "Dune Gateway",
        [new ContractObjective("Obj_Radar", "Destroy Radar", true, null), new ContractObjective("Obj_SAM", "Destroy SAM", false, null)],
        3, new EnemyMix(null, 1.2, 1.1), timeLimitSeconds, 3, 7000, 500, 20, new ContractStakes(3, 2, 4, 3, 0, 0), null, null, null, null, false);
}
