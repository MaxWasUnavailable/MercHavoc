using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The units forces field on other maps than their own (<see cref="UnitImport" />), by the content in
///     <see cref="FileName" /> (next to the plugin, read once at startup). A unit is copied from its scene
///     (<see cref="SceneImport" />) as the mission of a contract whose force fields it loads: behind the loading screen,
///     before the mission's scene loads (<see cref="BeforeMission" />), or from that scene when the unit stands in it. The
///     copy stays for the session, as the prefab of a <see cref="UnitGroupData" /> named <c>import:&lt;id&gt;</c>, which the
///     force director finds as it does the game's own.
/// </summary>
/// <remarks>
///     A unit that can't be imported is reported and isn't tried again in the session: boards leave it out from then on
///     (<see cref="Available" />), and a force that lists it is fielded without it (<see cref="ForcePlan" />).
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(UnitGroupData), nameof(UnitGroupData.Prefab))]
[RequiresMember(typeof(UnitGroupData), nameof(UnitGroupData.UnitGroupName))]
[RequiresMember(typeof(ObjectiveTarget), nameof(ObjectiveTarget.Target))]
internal static class UnitImports
{
    /// <summary>The self-check feature of imported units.</summary>
    public const string FeatureName = "Imported units";

    /// <summary>The unit import file's name.</summary>
    public const string FileName = "unit-imports.json";

    // Seconds the loading screen waits for imports before the mission loads without them.
    private const float Timeout = 30f;

    private static readonly Dictionary<string, UnitGroupData> Groups = new();
    private static readonly HashSet<string> Failed = [];

    private static ILogger _logger = null!;
    private static IReadOnlyList<UnitImport> _imports = [];

    internal static void Initialize(ILogger logger, string path)
    {
        _logger = logger;
        DebugState.Register("unit-imports", () => string.Join(", ", _imports.Select(i =>
            $"{i.Id}: {(Imported(i.Id) ? "imported" : Failed.Contains(i.Id) ? "failed" : "not imported")}")));
        if (!Features.IsEnabled(typeof(UnitImports)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; forces field no units of other maps");
            return;
        }

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the unit imports from {path}: {e.Message}; forces field no units of other maps");
            return;
        }

        var file = UnitImportFile.Parse(json);
        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        var scenes = Enumerable.Range(0, SceneManager.sceneCountInBuildSettings)
            .Select(i => Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i))).ToList();
        // With the scene's name as the game spells it, which loaded scenes are told by.
        _imports = file.Imports.Select(import => import with { Scene = scenes.Find(s => s.Equals(import.Scene, StringComparison.OrdinalIgnoreCase)) ?? "" })
            .Where(import => import.Scene != "").ToList();
        foreach (var import in file.Imports.Where(import => _imports.All(i => i.Id != import.Id)))
            logger.Error($"{FileName}: import '{import.Id}': the game has no scene '{import.Scene}'");
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>True while forces can be generated with the import <paramref name="id" />: it is known and hasn't failed.</summary>
    public static bool Available(string id) => _imports.Any(i => i.Id == id) && !Failed.Contains(id);

    /// <summary>
    ///     <paramref name="load" />, the loading of <paramref name="missionScene" />, after the units the running contract's
    ///     force fields from other scenes are imported; <paramref name="load" /> itself when there are none left to import.
    /// </summary>
    public static IEnumerator BeforeMission(IEnumerator load, string missionScene)
    {
        var wanted = Wanted().Where(i => i.Scene != missionScene).ToList();
        return wanted.Count == 0 ? load : ImportThen(load, wanted);
    }

    // The units the running contract's force fields that are still to be imported.
    private static IEnumerable<UnitImport> Wanted()
    {
        var fielded = ContractRun.Contract?.Force?.Imports ?? [];
        return _imports.Where(i => fielded.Contains(i.Id) && Available(i.Id) && !Imported(i.Id));
    }

    private static bool Imported(string id) => Groups.TryGetValue(id, out var group) && group.Prefab != null;

    private static IEnumerator ImportThen(IEnumerator load, IReadOnlyList<UnitImport> wanted)
    {
        var deadline = Time.realtimeSinceStartup + Timeout;
        foreach (var scene in wanted.GroupBy(i => i.Scene))
        {
            var started = Time.realtimeSinceStartup;
            var import = SceneImport.Run(scene.Key, loaded => Take(loaded, scene));
            while (Time.realtimeSinceStartup < deadline && Step(import))
                yield return null;
            Conclude(scene, started);
        }

        yield return Resources.UnloadUnusedAssets();
        while (load.MoveNext())
            yield return load.Current;
    }

    private static bool Step(IEnumerator import)
    {
        try
        {
            return import.MoveNext();
        }
        catch (Exception e)
        {
            _logger.Error("Could not import a force's units", e);
            return false;
        }
    }

    // A contract on the units' own map: they are copied from its scene before anything there starts.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !ContractRun.IsLoading(scene))
            return;
        var wanted = Wanted().Where(i => i.Scene == scene.name).ToList();
        if (wanted.Count == 0)
            return;

        var started = Time.realtimeSinceStartup;
        try
        {
            Take(scene, wanted);
        }
        catch (Exception e)
        {
            _logger.Error("Could not import a force's units", e);
        }

        Conclude(wanted, started);
    }

    private static void Take(Scene scene, IEnumerable<UnitImport> imports)
    {
        var units = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Unit>(true)).ToList();
        foreach (var import in imports)
        {
            var unit = units.FirstOrDefault(u => u.name == import.Unit);
            if (unit == null)
            {
                _logger.Error($"Import '{import.Id}': {scene.name} has no unit '{import.Unit}'");
                continue;
            }

            if (Groups.TryGetValue(import.Id, out var old))
                UnityEngine.Object.Destroy(old);
            var group = ScriptableObject.CreateInstance<UnitGroupData>();
            group.hideFlags = HideFlags.HideAndDontSave;
            group.name = group.UnitGroupName = ForceUnit.OfImport(import.Id);
            group.Prefab = SceneImport.Copy(unit.gameObject);
            Groups[import.Id] = group;
        }
    }

    private static void Conclude(IEnumerable<UnitImport> imports, float started)
    {
        var seconds = Time.realtimeSinceStartup - started;
        foreach (var import in imports)
        {
            if (Imported(import.Id))
            {
                _logger.Info($"Imported '{import.Id}' from {import.Scene} in {seconds:0.0} s");
                continue;
            }

            Failed.Add(import.Id);
            _logger.Error($"Import '{import.Id}' failed after {seconds:0.0} s; forces are fielded without it");
        }
    }
}
