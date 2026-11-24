using System.Collections.Generic;
using MercHavoc.Common.Commands;
using MercHavoc.DevTools.Dumps;
using UnityEngine.SceneManagement;

namespace MercHavoc.DevTools.Commands;

/// <summary>Dumps how the open scene's map is built (<see cref="MapDump" />); the file is named after the scene.</summary>
internal sealed class DumpMapCommand : ICommand
{
    public string Name => "dump-map";

    public string Usage => "";

    public string Description =>
        "Writes the open scene's tilemaps, tiles, colliders, pathfinding graphs, AI sectors, missions, camera bounds, lights and object counts to dumps/map-<scene>.json.";

    public string Execute(IReadOnlyList<string> args)
    {
        var scene = SceneManager.GetActiveScene();
        var tilemaps = MapDump.Tilemaps(scene);
        if (tilemaps.Count == 0)
            throw new CommandException("The open scene has no tilemap");
        return DumpFile.Write($"map-{scene.name}", "tilemaps", tilemaps.Count, MapDump.Of(scene, tilemaps));
    }
}
