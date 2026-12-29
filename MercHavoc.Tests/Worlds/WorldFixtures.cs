using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Maps;

namespace MercHavoc.Tests.Worlds;

/// <summary>
///     A shared world of four sectors, held by the militia and HIVE of <see cref="FactionFixtures" />, in which the maps of
///     <see cref="Contracts.ContractFixtures" /> have their places. The straight leg to the last sector is a day longer than
///     the way over the others.
/// </summary>
internal static class WorldFixtures
{
    public const string Json = """
        {
          "schemaVersion": 1, "start": "canyons",
          "war": { "moves": [25, 15, 20, 15, 25], "lean": 5, "fronts": { "min": 1, "max": 2 }, "opening": 6, "rest": 4, "limit": 3, "win": 1 },
          "sectors": [
            { "id": "canyons", "name": "Canyons", "biome": "forest", "holder": "militia", "home": true,
              "areas": [[10, 10], [20, 10]], "label": [10, 20], "stand": [0, 0],
              "places": [{ "map": "Small Town", "at": [5, 5] }, { "map": "Checkpoint", "at": [6, 6] }, { "layout": "quarry", "at": [7, 7] }] },
            { "id": "open-dunes", "name": "Open Dunes", "biome": "desert", "holder": "militia", "contest": { "by": "hive", "front": 5 },
              "areas": [[110, 10]], "label": [110, 20], "stand": [100, 0], "places": [{ "map": "Dune Gateway", "at": [105, 5] }] },
            { "id": "fortress-pass", "name": "Fortress Pass", "biome": "desert", "holder": "hive",
              "areas": [[210, 10]], "label": [210, 20], "stand": [200, 0], "places": [{ "map": "Crossing", "at": [200, 50] }] },
            { "id": "frozen-wastes", "name": "Frozen Wastes", "biome": "snow", "holder": "hive", "home": true,
              "areas": [[310, 10]], "label": [310, 20], "stand": [300, 100] }
          ],
          "legs": [
            { "between": ["canyons", "open-dunes"], "days": 1, "way": [[50, 0]] },
            { "between": ["fortress-pass", "open-dunes"], "days": 1 },
            { "between": ["fortress-pass", "frozen-wastes"], "days": 2, "water": true, "way": [[300, 0]] },
            { "between": ["canyons", "frozen-wastes"], "days": 5 }
          ]
        }
        """;

    public static WorldFile Parse(string json = Json) => WorldFile.Parse(json, Factions(), [MapFixtures.Layout()]);

    public static World World()
    {
        var file = Parse();
        file.Errors.Should().BeEmpty();
        return file.World!;
    }

    /// <summary>The shipped world, read against the shipped factions and maps; a problem in it fails the test.</summary>
    public static World Shipped()
    {
        var file = WorldFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "world.json")),
            FactionFixtures.ShippedFactions(), MapFixtures.Shipped().Layouts);
        file.Errors.Should().BeEmpty();
        return file.World!;
    }

    private static IReadOnlyList<Faction> Factions() => FactionFixtures.Factions(json => json
        .Replace("\"kind\": \"hive\",", $"\"kind\": \"hive\", \"short\": \"HIVE\", \"holds\": \"hive\", {Look("#700000", "#C00000")},")
        .Replace("\"kind\": \"military\",", $"\"kind\": \"military\", \"short\": \"the Militia\", \"holds\": \"militia\", {Look("#000070", "#0000C0")},"));

    /// <summary>The colours and the emblem a faction needs to hold sectors, as JSON.</summary>
    public static string Look(string colour, string stripe) =>
        $"\"colour\": \"{colour}\", \"stripe\": \"{stripe}\", \"emblem\": [{string.Join(", ", Enumerable.Repeat("\"#.........#\"", Emblem.Size))}]";
}
