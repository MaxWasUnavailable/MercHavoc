using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using MercHavoc.Core.Maps;
using MercHavoc.Tests.Factions;

namespace MercHavoc.Tests.Maps;

/// <summary>A shell and a layout on it.</summary>
internal static class MapFixtures
{
    public const string Shells = """
        {
          "schemaVersion": 1,
          "shells": {
            "M_Town": {
              "pieces": { "Hut": [10, 20], "Crate": [4, 2], "Stamp": [] },
              "roads": { "Highway": [40, 16] },
              "lines": ["Track"],
              "tiles": ["Brick", "Slab"]
            }
          },
          "units": { "Hauler": { "size": [6, 12], "parts": ["Cab", "Crane"] } }
        }
        """;

    public const string Json = """
        {
          "schemaVersion": 1,
          "id": "quarry", "name": "Quarry", "shell": "M_Town", "width": 400, "height": 350,
          "ground": "#B88F52", "road": "#5C5650",
          "spawns": [[30, 40]],
          "exits": [[360, 60]],
          "sectors": [
            { "name": "Sector_Pit", "area": [[200, 200], [390, 200], [390, 340]], "spawn": [[350, 300]], "defend": [[300, 250]], "connected": ["Sector_Yard"] },
            { "name": "Sector_Yard", "area": [[20, 200], [180, 200], [180, 340]], "spawn": [[60, 300]], "defend": [[100, 250]] }
          ],
          "convoys": [ [[20, 200], [380, 200]] ],
          "targets": { "Obj_Cargo": [ { "x": 120, "y": 240, "rotation": 90 } ] },
          "imports": { "Pylon": "M_Path" },
          "guns": [ { "id": "gun", "name": "Pylon", "x": 250, "y": 50 } ],
          "wrecks": [
            { "id": "wreck", "unit": "Hauler", "x": 60, "y": 60, "rotation": 90, "burn": 0.5, "tint": "#C0B0A0", "without": ["Cab"], "moved": [ { "part": "Crane", "x": 4, "y": -2, "rotation": 30 } ] }
          ],
          "rocks": [ { "id": "rock", "points": [[100, 100], [120, 100], [120, 120], [110, 110], [100, 120]] } ],
          "water": [ { "id": "dock", "points": [[300, 10], [340, 10], [340, 30], [300, 30]] } ],
          "clearGround": true,
          "lines": [
            { "id": "road", "name": "Track", "points": [[20, 160], [380, 160]], "road": true },
            { "id": "track", "name": "Track", "points": [[20, 180], [380, 180]] }
          ],
          "pieces": [
            { "id": "hut", "name": "Hut", "x": 200, "y": 100, "rotation": 90 },
            { "id": "bridge", "name": "Highway", "x": 200, "y": 200 },
            { "id": "big crate", "name": "Crate", "x": 250, "y": 250, "scale": 3 }
          ],
          "buildings": [ { "id": "floor", "template": "Hut", "x": 300, "y": 100, "cell": 2, "legend": { "s": "floor:Slab" }, "size": [20, 10] } ],
          "compounds": [
            {
              "id": "yard", "x": 100, "y": 300, "rotation": 90,
              "lines": [ { "id": "yard line", "name": "Track", "points": [[0, 0], [10, 0]] } ],
              "pieces": [ { "id": "crate", "name": "Crate", "x": 10, "y": 0 } ],
              "buildings": [ { "id": "shed", "template": "Hut", "x": 0, "y": 10, "cell": 2, "legend": { "#": "wall:Brick", ".": "floor:Slab" }, "under": "Slab", "rows": ["###", "#.#", "# #"] } ]
            }
          ],
          "lamps": [
            { "id": "lamp", "x": 150, "y": 60 },
            { "id": "small lamp", "x": 170, "y": 70, "size": 5, "colour": "#476EFF" }
          ]
        }
        """;

    public static MapShell Shell() => ShellFile().Shells["M_Town"];

    public static MapShellFile ShellFile() => MapShellFile.Parse(Shells);

    public static MapLayoutFile Parse(string json) => Parse(("quarry.json", json));

    public static MapLayoutFile Parse(params (string Source, string Json)[] files) => MapLayoutFile.Parse(files, ShellFile());

    public static MapLayout Layout()
    {
        var file = Parse(Json);
        file.Errors.Should().BeEmpty();
        return file.Layouts[0];
    }

    /// <summary>The shipped shells; a problem in them fails the test.</summary>
    public static MapShellFile ShippedShells()
    {
        var file = MapShellFile.Parse(File.ReadAllText(ContentPath("map-shells.json")));
        file.Errors.Should().BeEmpty();
        return file;
    }

    /// <summary>The shipped layouts; a problem in them fails the test.</summary>
    public static MapLayoutFile Shipped()
    {
        var file = MapLayoutFile.Parse(FactionFixtures.FilesIn(ContentPath("maps")), ShippedShells());
        file.Errors.Should().BeEmpty();
        return file;
    }

    private static string ContentPath(string name) => Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", name);
}
