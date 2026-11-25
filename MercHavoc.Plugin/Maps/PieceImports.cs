using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Commands;
using MercHavoc.Plugin.Contracts;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Maps;

/// <summary>
///     Units layouts take from other scenes (<see cref="Core.Maps.MapLayout.Imports" />), copied (<see cref="SceneImport" />)
///     behind the loading screen as the mission of a contract on such a layout first loads. The copies stay for the session; a
///     unit that can't be imported has its layout refused as it is built.
/// </summary>
internal static class PieceImports
{
    private static readonly Dictionary<string, GameObject> Units = new();
    private static ILogger _logger = null!;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("map-imports", () => string.Join(", ", Units.Keys));
    }

    /// <summary>The unit's copy, or null when it isn't imported.</summary>
    public static GameObject? Find(string unit) => Units.TryGetValue(unit, out var copy) && copy != null ? copy : null;

    /// <summary>
    ///     <paramref name="load" />, the loading of the running contract's mission scene, after the units of its layout are
    ///     imported; <paramref name="load" /> itself when there are none left to import.
    /// </summary>
    public static IEnumerator BeforeMission(IEnumerator load)
    {
        var wanted = MapLayouts.Find(ContractRun.Contract?.Layout)?.Imports.Where(i => Find(i.Key) == null).ToList();
        return wanted is { Count: > 0 } ? ImportThen(load, wanted) : load;
    }

    private static IEnumerator ImportThen(IEnumerator load, IReadOnlyList<KeyValuePair<string, string>> wanted)
    {
        var started = Time.realtimeSinceStartup;
        foreach (var scene in wanted.GroupBy(i => i.Value, i => i.Key))
        {
            var import = SceneImport.Run(SceneImport.NameInGame(scene.Key) ?? scene.Key, loaded => Take(loaded, scene));
            while (Time.realtimeSinceStartup < started + SceneImport.Timeout && SceneImport.Step(import, _logger, "Could not import a map's units"))
                yield return null;
            foreach (var unit in scene)
                if (Find(unit) != null)
                    _logger.Info($"Imported '{unit}' from {scene.Key} in {Time.realtimeSinceStartup - started:0.0} s");
                else
                    _logger.Error($"Could not import '{unit}' from {scene.Key}");
        }

        yield return Resources.UnloadUnusedAssets();
        while (load.MoveNext())
            yield return load.Current;
    }

    private static void Take(Scene scene, IEnumerable<string> wanted)
    {
        var units = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Unit>(true)).ToList();
        foreach (var name in wanted)
            if (units.Find(u => u.name.StartsWith(name, StringComparison.Ordinal)) is { } unit && unit != null)
                Units[name] = SceneImport.Copy(unit.gameObject);
    }
}
