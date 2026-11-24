using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using Pathfinding;
using UI.TacMap;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Turns a contract's map (<see cref="Contract.Turned" />) by 180 degrees about the centre of its camera bounds: the
///     layout, the missions with everything that belongs to them (spawn and exit points, objectives, escort paths) and
///     the AI command's sectors and waves. The A* graphs are turned with it, and the tac map shows its image turned.
/// </summary>
/// <remarks>
///     It runs on <see cref="SceneManager.sceneLoaded" /> for the contract's mission scene, before the scene's first
///     <c>Start</c>, so whatever reads the map afterwards reads the turned one. When it fails, the map is left as made.
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(DynamicObstaclePathfindingUpdater), nameof(DynamicObstaclePathfindingUpdater._startPosition))]
[RequiresMember(typeof(DynamicObstaclePathfindingUpdater), nameof(DynamicObstaclePathfindingUpdater._dynamicObstacle))]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnSelectedMissionSceneLoaded))]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._mapImage))]
internal static class TurnedMap
{
    /// <summary>The self-check feature of turned maps.</summary>
    public const string FeatureName = "Turned maps";

    private static readonly Quaternion HalfTurn = new(0, 0, 1, 0);
    private static readonly TurnedImage TacMap = new();

    private static ILogger _logger = null!;
    private static Vector2? _size;
    private static string _last = "none";

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(TurnedMap)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; contracts are played on maps as made");
            return;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneLoadManager.OnSelectedMissionSceneLoaded += OnMissionLoaded;
        DebugState.Register("turned-map", () => _last);
    }

    /// <summary>True when the map of <paramref name="contract" /> is played turned.</summary>
    public static bool Applies(Contract contract) => contract.Turned && Features.IsEnabled(typeof(TurnedMap));

    /// <summary>True when the loaded mission scene's map is turned.</summary>
    public static bool IsTurned => _size != null;

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;
        _size = null;
        if (!ContractRun.IsLoading(scene) || ContractRun.Contract is not { Turned: true } contract)
            return;

        try
        {
            var watch = Stopwatch.StartNew();
            _size = Turn(scene);
            _last = $"{scene.name} turned in {watch.ElapsedMilliseconds} ms";
            _logger.Info($"Contract '{contract.Name}': {_last}");
        }
        catch (Exception e)
        {
            _last = $"{scene.name} could not be turned";
            _logger.Error($"Contract '{contract.Name}': {_last}; it is played as made", e);
        }
    }

    // The tac map has taken its image from the map's data in its Start.
    private static void OnMissionLoaded(MissionData mission)
    {
        if (_size is not { } size)
            return;
        try
        {
            foreach (var tacMap in Object.FindObjectsByType<TacMapHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (tacMap._mapImage != null && tacMap._mapImage.sprite != null)
                    tacMap._mapImage.sprite = TacMap.Of(tacMap._mapImage.sprite, size);
        }
        catch (Exception e)
        {
            _logger.Error("Could not turn the tac map's image", e);
        }
    }

    // Turns the map of a scene that has not started yet; returns its size.
    private static Vector2 Turn(Scene scene)
    {
        if (MapBounds.Current is not { } bounds)
            throw new InvalidOperationException("The scene has no camera bounds.");
        if (AstarPath.active == null)
            throw new InvalidOperationException("The scene has no pathfinding.");
        Vector2 centre = new(bounds.Centre.X, bounds.Centre.Y), size = new(bounds.Max.X - bounds.Min.X, bounds.Max.Y - bounds.Min.Y);
        // What the map's objects changed as they loaded belongs to the map as made.
        AstarPath.active.FlushGraphUpdates();
        var turned = new List<Transform>();
        var graphs = new List<GridGraph>();
        try
        {
            foreach (var root in scene.GetRootGameObjects().Where(IsMap).Select(r => r.transform))
            {
                Turn(root, centre);
                turned.Add(root);
            }

            foreach (var graph in AstarPath.active.data.graphs.OfType<GridGraph>())
            {
                Turn(graph, centre);
                graphs.Add(graph);
            }
        }
        catch
        {
            foreach (var root in turned)
                Turn(root, centre);
            foreach (var graph in graphs)
                Turn(graph, centre);
            throw;
        }
        finally
        {
            Physics2D.SyncTransforms();
        }

        foreach (var obstacle in turned.SelectMany(r => r.GetComponentsInChildren<DynamicObstaclePathfindingUpdater>()))
            Settle(obstacle);
        return size;
    }

    private static void Turn(Transform root, Vector3 centre) =>
        root.SetPositionAndRotation(Turned(root.position, centre), HalfTurn * root.rotation);

    // A graph's nodes are moved, not scanned again: a scan would miss the objective structures, which are switched off
    // until the mission starts.
    private static void Turn(GridGraph graph, Vector3 centre)
    {
        AstarPath.active.AddWorkItem(() => graph.RelocateNodes(
            Turned(graph.center, centre), HalfTurn * Quaternion.Euler(graph.rotation), graph.nodeSize, graph.aspectRatio, graph.isometricAngle));
        AstarPath.active.FlushWorkItems();
    }

    // An obstacle that finds itself away from where it was switched on updates the graphs by itself from then on.
    private static void Settle(DynamicObstaclePathfindingUpdater obstacle)
    {
        obstacle._startPosition = obstacle.transform.position;
        try
        {
            // Takes its present bounds, as after a scan.
            if (obstacle._dynamicObstacle != null)
                obstacle._dynamicObstacle.OnPostScan();
        }
        catch (Exception e)
        {
            _logger.Error($"Could not settle the obstacle '{obstacle.name}' on the turned map", e);
        }
    }

    private static Vector3 Turned(Vector3 point, Vector3 centre) => new(2 * centre.x - point.x, 2 * centre.y - point.y, point.z);

    // The scene's roots but its services (cameras and HUD, pathfinding, lighting, managers).
    private static bool IsMap(GameObject root) =>
        root.GetComponentInChildren<Camera>(true) == null &&
        (root.GetComponentInChildren<SpriteRenderer>(true) != null || root.GetComponentInChildren<Collider2D>(true) != null ||
         root.GetComponentInChildren<MissionHandler>(true) != null);
}
