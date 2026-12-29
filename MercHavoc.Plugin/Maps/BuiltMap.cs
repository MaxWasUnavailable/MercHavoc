using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Maps;
using MercHavoc.Plugin.Contracts;
using UI.TacMap;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Maps;

/// <summary>
///     Builds the layout of a contract (<see cref="Contract.Layout" />) in its mission scene, and shows the layout's picture on the
///     tac map.
/// </summary>
/// <remarks>
///     It runs on <see cref="SceneManager.sceneLoaded" /> for the contract's mission scene, before the scene's first
///     <c>Start</c> and before <see cref="TurnedMap" />, which turns a built map as any other. What it changes is in the scene and
///     goes with it: the map's own data and picture are left alone. A layout the scene lacks something for is refused before
///     anything changes, and the mission is played on the scene's own map; a layout that fails halfway fails the mission
///     (<see cref="RequireWhole" />).
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnSelectedMissionSceneLoaded))]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._mapImage))]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._resizeTransform))]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._gridRenderer))]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._imageSize))]
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner._spawnPoints))]
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner._exitPoints))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._missionObjects))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._objectives))]
[RequiresMember(typeof(DynamicObstaclePathfindingUpdater), nameof(DynamicObstaclePathfindingUpdater._startPosition))]
[RequiresMember(typeof(EscortController), nameof(EscortController._escortPoints))]
[RequiresMember(typeof(DroneCollectTarget), nameof(DroneCollectTarget._droneSpawnPoint))]
[RequiresMember(typeof(DroneCollectTarget), nameof(DroneCollectTarget._droneExitPoint))]
[RequiresMember(typeof(AICommand), nameof(AICommand._sectors))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector._sectorSpawnPoints))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector._sectorDefendPoints))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector._connectedSectors))]
[RequiresMember(typeof(AICommandWaves), nameof(AICommandWaves._spawnAreas))]
[RequiresMember(typeof(DistanceDisabler), nameof(DistanceDisabler._gameData))]
[RequiresMember(typeof(DistanceDisabler), nameof(DistanceDisabler._gameObjects))]
internal static class BuiltMap
{
    /// <summary>The self-check feature of hand-made maps.</summary>
    public const string FeatureName = "Hand-made maps";

    private static ILogger _logger = null!;
    private static MapLayout? _built;
    private static bool _broken;
    private static string _last = "none";

    /// <summary>True when layouts can be built.</summary>
    public static bool Available => Features.IsEnabled(typeof(BuiltMap));

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Available)
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; no contracts on hand-made maps are offered");
            return;
        }

        PieceImports.Initialize(logger);
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneLoadManager.OnSelectedMissionSceneLoaded += OnMissionLoaded;
        DebugState.Register("built-map", () => _last);
    }

    /// <summary>The layout built in the loaded scene, or null.</summary>
    public static MapLayout? Current => _built;

    /// <summary>Throws when the loaded scene's map was left half built.</summary>
    public static void RequireWhole()
    {
        if (_broken)
            throw new InvalidOperationException("Its map could not be built.");
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;
        _built = null;
        _broken = false;
        if (!ContractRun.IsLoading(scene) || ContractRun.Contract is not { Layout: { } id } contract || MapLayouts.Find(id) is not { } layout)
            return;

        var watch = Stopwatch.StartNew();
        try
        {
            var mission = ContractRun.Handler();
            if (mission == null)
                throw new InvalidOperationException("The scene has no handler of the mission.");
            var builder = new MapBuilder(layout, new ShellPieces(scene), mission);
            var problems = builder.Missing().Select(p => $"missing {p}").ToList();
            if (problems.Count > 0)
            {
                _last = $"{id} is refused";
                MapLayouts.Refuse(layout, problems, _logger);
                return;
            }

            _broken = true;
            builder.BuildTerrain(contract.Objectives.SelectMany(o => o.Spec?.Protect?.Guns ?? []).ToList());
            builder.SetPlaces(layout.Convoys.Count == 0 ? [] : SeededRandom.From($"{contract.Id}/convoy").Pick(layout.Convoys));
            builder.Finish();
            _broken = false;
            _built = layout;
            _last = $"{id} built in {scene.name} in {watch.ElapsedMilliseconds} ms";
            _logger.Info($"Contract '{contract.Name}': {_last}");
        }
        catch (Exception e)
        {
            _last = $"{id} could not be built in {scene.name}";
            _logger.Error($"Contract '{contract.Name}': {_last}", e);
            MapLayouts.Refuse(layout, ["it could not be built"], _logger);
        }
    }

    // The tac map has taken its image, and its size from it, from the map's data in its Start.
    private static void OnMissionLoaded(MissionData mission)
    {
        if (_built is not { } layout)
            return;
        try
        {
            foreach (var tacMap in Object.FindObjectsByType<TacMapHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t._mapImage != null))
            {
                MapLayouts.Show(layout, tacMap._mapImage, tacMap._resizeTransform, tacMap._gridRenderer);
                tacMap._imageSize = tacMap._mapImage.rectTransform.rect.size;
            }
        }
        catch (Exception e)
        {
            _logger.Error("Could not show the map's picture on the tac map", e);
        }
    }
}
