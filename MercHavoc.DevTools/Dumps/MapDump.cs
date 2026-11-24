using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AI.Commanding;
using Cinemachine;
using Destructible;
using FunkyCode;
using Newtonsoft.Json.Linq;
using Pathfinding;
using UI.TacMap;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace MercHavoc.DevTools.Dumps;

/// <summary>
///     Describes how a mission scene's map is built: the tilemaps with their tiles, colliders, occluders and destruction,
///     the A* graphs, the AI command's sectors and wave areas, the missions with their player spawn and exit points, the
///     camera bounds, the lights, and the objects under each scene root counted by component and by collider name, spawned units included.
/// </summary>
internal static class MapDump
{
    private static readonly Regex InstanceSuffix = new(@"(\s*\(\d+\)|_\d+|\(Clone\))+$");

    public static IReadOnlyList<Tilemap> Tilemaps(Scene scene) => InScene<Tilemap>(scene).ToList();

    public static JObject Of(Scene scene, IReadOnlyList<Tilemap> tilemaps) => new()
    {
        ["grids"] = DumpFile.ToArray(InScene<Grid>(scene).Select(g => new
        {
            path = PathOf(g.transform),
            position = Vector(g.transform.position),
            angle = PrefabDump.Round(g.transform.eulerAngles.z),
            scale = Vector(g.transform.lossyScale),
            cellSize = Vector(g.cellSize),
            layout = g.cellLayout
        })),
        ["tilemaps"] = DumpFile.ToArray(tilemaps.Select(DescribeTilemap)),
        ["pathfinding"] = DescribePathfinding(scene),
        ["ai"] = DescribeAi(scene),
        ["missions"] = DescribeMissions(scene),
        ["camera"] = DescribeCamera(scene),
        ["lights"] = DescribeLights(scene),
        ["roots"] = DumpFile.ToArray(scene.GetRootGameObjects().Select(DescribeRoot))
    };

    private static object DescribeTilemap(Tilemap tilemap)
    {
        var bounds = tilemap.cellBounds;
        var tiles = tilemap.GetTilesBlock(bounds).Where(t => t != null).ToList();
        var renderer = tilemap.GetComponent<TilemapRenderer>();
        var collider = tilemap.GetComponent<TilemapCollider2D>();
        var composite = tilemap.GetComponentInParent<CompositeCollider2D>(true);
        var destructible = tilemap.GetComponentInParent<DestructibleTilemap>(true);
        var occluder = tilemap.GetComponent<LightTilemapCollider2D>();
        return new
        {
            path = PathOf(tilemap.transform),
            active = tilemap.gameObject.activeInHierarchy,
            layer = LayerMask.LayerToName(tilemap.gameObject.layer),
            position = Vector(tilemap.transform.position),
            cellSize = Vector(tilemap.cellSize),
            bounds = FormattableString.Invariant($"{bounds.xMin},{bounds.yMin} {bounds.size.x}x{bounds.size.y}"),
            sorting = renderer == null ? null : $"{renderer.sortingLayerName} {renderer.sortingOrder}",
            material = renderer == null ? null : DumpFile.NameOf(renderer.sharedMaterial),
            tileCount = tiles.Count,
            tiles = tiles.GroupBy(t => $"{t.name} ({t.GetType().Name})").OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count()),
            collider = collider == null ? null : new { collider.enabled, operation = collider.compositeOperation.ToString() },
            composite = composite == null
                ? null
                : new
                {
                    path = PathOf(composite.transform),
                    generation = composite.generationType.ToString(),
                    geometry = composite.geometryType.ToString(),
                    paths = composite.pathCount,
                    points = composite.pointCount
                },
            destructible = destructible == null
                ? null
                : new
                {
                    path = PathOf(destructible.transform),
                    armor = destructible.Armor,
                    graphUpdater = destructible._graphUpdater == null ? null : PathOf(destructible._graphUpdater.transform),
                    ambientOcclusion = destructible._aoHandler != null
                },
            occluder = occluder == null
                ? null
                : new { occluder.enabled, map = occluder.mapType.ToString(), shadow = occluder.rectangle.shadowType.ToString(), tiles = occluder.GetTileList()?.Count },
            components = Components(tilemap.gameObject)
        };
    }

    private static JObject DescribePathfinding(Scene scene)
    {
        var path = AstarPath.active;
        if (path == null)
            return new JObject { ["active"] = false };
        return (JObject)DumpFile.ToToken(new
        {
            active = true,
            path.scanOnStartup,
            path.data.cacheStartup,
            lastScanSeconds = path.lastScanTime,
            threads = path.threadCount.ToString(),
            path.batchGraphUpdates,
            graphs = path.data.graphs.Where(g => g != null).Select(DescribeGraph).ToArray(),
            updateScenes = InScene<GraphUpdateScene>(scene).Count(),
            obstacles = InScene<DynamicObstacle>(scene).Count(),
            cuts = InScene<NavmeshCut>(scene).Count()
        });
    }

    private static object DescribeGraph(NavGraph graph)
    {
        var nodes = 0;
        var walkable = 0;
        graph.GetNodes(n =>
        {
            nodes++;
            if (n.Walkable) walkable++;
        });
        return new
        {
            graph.name,
            type = graph.GetType().Name,
            nodes,
            walkable,
            grid = graph is not GridGraph grid
                ? null
                : new
                {
                    grid.width,
                    grid.depth,
                    grid.nodeSize,
                    center = Vector(grid.center),
                    rotation = Vector(grid.rotation),
                    grid.erodeIterations,
                    grid.cutCorners,
                    neighbours = grid.neighbours.ToString(),
                    collision = new
                    {
                        grid.collision.use2D,
                        type = grid.collision.type.ToString(),
                        grid.collision.diameter,
                        mask = Layers(grid.collision.mask)
                    },
                    rules = grid.rules.GetRules().Select(r => r.GetType().Name).ToArray()
                }
        };
    }

    private static JArray DescribeAi(Scene scene) => DumpFile.ToArray(InScene<AICommand>(scene).Select(c => new
    {
        path = PathOf(c.transform),
        active = c.isActiveAndEnabled,
        minSpawnPoints = c._minSpawnPoints,
        maxSpawnPoints = c._maxSpawnPoints,
        sectors = c.GetComponentsInChildren<AICommandSector>(true).Select(s => new
        {
            s.name,
            active = s.isActiveAndEnabled,
            position = Vector(s.transform.position),
            s.SectorPriority,
            requireBeacon = s._requireBeacon,
            spawnOnInit = s._spawnOnInit,
            lists = s.UnitGroupSpawnLists?.Select(DumpFile.NameOf).ToArray(),
            connected = s._connectedSectors?.Select(DumpFile.NameOf).ToArray(),
            spawn = Points(s.GetComponentsInChildren<SectorSpawnPoint>(true)),
            defend = Points(s.GetComponentsInChildren<SectorDefensePoint>(true)),
            beacons = Points(s.GetComponentsInChildren<SectorBeaconPoint>(true)),
            colliders = s.GetComponentsInChildren<SectorCollider>(true).SelectMany(k => k.GetComponents<Collider2D>())
                .Select(k => $"{k.GetType().Name} {LayerMask.LayerToName(k.gameObject.layer)} {BoundsOf(k.bounds)}").ToArray()
        }).ToArray(),
        waveAreas = c.GetComponentsInChildren<WaveSpawnArea>(true).Select(a => new
        {
            a.name,
            position = Vector(a.transform.position),
            connected = a._connectedSectors?.Select(DumpFile.NameOf).ToArray(),
            spawn = Points(a.GetComponentsInChildren<SectorSpawnPoint>(true))
        }).ToArray()
    }));

    private static JArray DescribeMissions(Scene scene) => DumpFile.ToArray(InScene<MissionHandler>(scene).Select(h =>
    {
        var spawner = h.GetComponent<MissionPlayerSpawner>();
        var map = h._missionData == null ? null : h._missionData.MapData;
        return new
        {
            path = PathOf(h.transform),
            mission = DumpFile.NameOf(h._missionData),
            map = DumpFile.NameOf(map),
            preview = map == null || map.MapPreview == null ? null : Vector(map.MapPreview.rect.size),
            spawn = spawner == null ? null : Points(spawner._spawnPoints),
            exits = spawner == null ? null : Points(spawner._exitPoints),
            exit = h._exitObject == null ? null : PathOf(h._exitObject.transform),
            missionObjects = h._missionObjects?.Length,
            objectives = h._objectives?.Where(o => o != null).Select(o => new
            {
                data = DumpFile.NameOf(o.MissionObjectiveData),
                randomized = o._randomizeActiveTargets ? o._randomTargetsCount : (int?)null,
                targets = o.Targets?.Where(t => t != null).Select(t =>
                    $"{t.GetType().Name} {(t.Target == null ? "none" : $"{t.Target.name} {Point(t.Target.transform)}")}").ToArray()
            }).ToArray()
        };
    }));

    private static JObject DescribeCamera(Scene scene)
    {
        var confiner = InScene<CinemachineConfiner2D>(scene).FirstOrDefault();
        var shape = confiner == null ? null : confiner.m_BoundingShape2D;
        return (JObject)DumpFile.ToToken(new
        {
            confiner = confiner == null ? null : PathOf(confiner.transform),
            shape = shape == null ? null : $"{PathOf(shape.transform)} {shape.GetType().Name} {BoundsOf(shape.bounds)}",
            tacMaps = InScene<TacMapHandler>(scene).Select(t => PathOf(t.transform)).ToArray()
        });
    }

    private static JObject DescribeLights(Scene scene) => (JObject)DumpFile.ToToken(new
    {
        lights = InScene<Light2D>(scene).Count(),
        cycles = InScene<LightCycle>(scene).Count(),
        darkness = Lighting2D.Profile.lightmapPresets.list.Select(p => $"{p.name} #{ColorUtility.ToHtmlStringRGBA(p.darknessColor)}").ToArray(),
        colliders = InScene<LightCollider2D>(scene).Count(),
        tilemapColliders = InScene<LightTilemapCollider2D>(scene).Count(),
        shadowMeshes = InScene<ShadowMeshGenerator>(scene).Select(g => $"{PathOf(g.transform)} of {DumpFile.NameOf(g.wallMap)}").ToArray()
    });

    private static object DescribeRoot(GameObject root)
    {
        var components = root.GetComponentsInChildren<Component>(true).Where(c => c != null && c is not Transform);
        return new
        {
            root.name,
            active = root.activeSelf,
            transforms = root.GetComponentsInChildren<Transform>(true).Length,
            children = root.transform.Cast<Transform>().Select(c => $"{c.name}{(c.gameObject.activeSelf ? "" : " (off)")}").ToArray(),
            components = components.GroupBy(c => c.GetType().Name).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count()),
            colliderObjects = root.GetComponentsInChildren<Collider2D>(true)
                .GroupBy(c => $"{InstanceSuffix.Replace(c.name, "")} [{LayerMask.LayerToName(c.gameObject.layer)}]")
                .OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count())
        };
    }

    /// <summary>Components of type <typeparamref name="T" /> in the scene in hierarchy order, inactive ones included.</summary>
    private static IEnumerable<T> InScene<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true));

    private static string[] Components(GameObject go) =>
        go.GetComponents<Component>().Where(c => c != null && c is not Transform).Select(c => c.GetType().Name).ToArray();

    private static string[] Points(IEnumerable<Component>? points) =>
        (points ?? []).Where(p => p != null).Select(Point).ToArray();

    private static string[] Layers(LayerMask mask) =>
        Enumerable.Range(0, 32).Where(i => (mask.value & (1 << i)) != 0).Select(i => $"{i} {LayerMask.LayerToName(i)}".TrimEnd()).ToArray();

    private static string PathOf(Transform transform) =>
        transform.parent == null ? transform.name : $"{PathOf(transform.parent)}/{transform.name}";

    private static string Point(Component component)
    {
        var position = component.transform.position;
        return FormattableString.Invariant($"{position.x:0.###},{position.y:0.###}");
    }

    private static string BoundsOf(Bounds b) =>
        FormattableString.Invariant($"{b.min.x:0.#},{b.min.y:0.#} {b.size.x:0.#}x{b.size.y:0.#}");

    private static float[] Vector(Vector3 v) => [PrefabDump.Round(v.x), PrefabDump.Round(v.y)];
}
