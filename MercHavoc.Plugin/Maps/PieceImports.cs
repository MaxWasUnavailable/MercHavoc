using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Maps;
using MercHavoc.Plugin.GameMode;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Maps;

/// <summary>
///     Units layouts take from other scenes (<see cref="MapLayout.Imports" />), copied once as the main game menu first loads: the
///     scene is loaded beside the menu with its objects switched off, the units are copied, and the scene is unloaded. The copies
///     stay, switched off, for the rest of the session.
/// </summary>
internal sealed class PieceImports : MonoBehaviour
{
    private static readonly Dictionary<string, GameObject> Units = new();
    private static ILogger _logger = null!;
    private static IReadOnlyList<(string Unit, string Scene)> _wanted = [];
    private static PieceImports? _runner;
    private static bool _running;

    internal static void Initialize(ILogger logger, IEnumerable<MapLayout> layouts)
    {
        _logger = logger;
        _wanted = layouts.SelectMany(l => l.Imports).Select(i => (i.Key, i.Value)).Distinct().ToList();
        if (_wanted.Count == 0)
            return;
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (mode == LoadSceneMode.Single && scene.name == SessionFlow.HubScene)
                Begin();
        };
        DebugState.Register("map-imports", () => _running ? "importing" : $"{Units.Count} of {_wanted.Count}");
    }

    /// <summary>The unit's copy, switched off, or null when it isn't imported.</summary>
    public static GameObject? Find(string unit) => Units.TryGetValue(unit, out var copy) ? copy : null;

    private static void Begin()
    {
        if (_running || _wanted.All(w => Units.ContainsKey(w.Unit)))
            return;
        if (_runner == null)
        {
            var host = new GameObject("MercHavoc.PieceImports") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            _runner = host.AddComponent<PieceImports>();
        }

        _running = true;
        _runner.StartCoroutine(Run());
    }

    // A scene that is replaced while it is imported is left for the next time the menu loads.
    private static IEnumerator Run()
    {
        foreach (var scene in _wanted.Where(w => !Units.ContainsKey(w.Unit)).GroupBy(w => w.Scene, w => w.Unit))
            yield return Import(scene.Key, scene.ToList());
        yield return Resources.UnloadUnusedAssets();
        _running = false;
    }

    private static IEnumerator Import(string name, IReadOnlyList<string> units)
    {
        var started = Time.realtimeSinceStartup;
        var menu = SceneManager.GetActiveScene();
        Scene loaded = default;
        void SwitchOff(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || scene.name != name)
                return;
            loaded = scene;
            foreach (var root in scene.GetRootGameObjects())
                root.SetActive(false);
        }

        SceneManager.sceneLoaded += SwitchOff;
        var load = SceneManager.LoadSceneAsync(name, LoadSceneMode.Additive);
        yield return load;
        SceneManager.sceneLoaded -= SwitchOff;
        if (!loaded.IsValid() || !loaded.isLoaded)
        {
            _logger.Warn($"Could not load {name} for the maps that take units from it");
            yield break;
        }

        try
        {
            if (menu.isLoaded)
                SceneManager.SetActiveScene(menu);
            Copy(loaded, units);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not copy units from {name}", e);
        }

        yield return SceneManager.UnloadSceneAsync(loaded);
        _logger.Info($"Imported {units.Count(Units.ContainsKey)} of {units.Count} unit(s) from {name} in {Time.realtimeSinceStartup - started:0.0} s");
    }

    private static void Copy(Scene scene, IReadOnlyList<string> units)
    {
        var found = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Unit>(true)).ToList();
        foreach (var name in units)
        {
            var unit = found.FirstOrDefault(u => u.name.StartsWith(name, StringComparison.Ordinal));
            if (unit == null)
                continue;
            // Under the runner, which is switched on, a copy of an active object would wake.
            var holder = new GameObject(name);
            holder.SetActive(false);
            holder.transform.SetParent(_runner!.transform);
            var copy = Object.Instantiate(unit.gameObject, holder.transform);
            copy.name = name;
            copy.SetActive(true);
            Units[name] = copy;
        }
    }
}
