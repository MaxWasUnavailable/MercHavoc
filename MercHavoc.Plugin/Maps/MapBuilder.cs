using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AI.Commanding;
using Cinemachine;
using Destructible;
using FunkyCode;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Maps;
using Pathfinding;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.U2D;
using Numerics = System.Numerics;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Maps;

/// <summary>
///     Builds a layout (<see cref="MapLayout" />) in its loaded shell scene, before the scene's first <c>Start</c>. Its parts are
///     copies of the shell's own objects, which are switched off afterwards; the shell's managers, player, HUD, missions and AI
///     command stay. Nothing outside the scene changes.
/// </summary>
internal sealed class MapBuilder(MapLayout layout, ShellPieces shell, MissionHandler mission)
{
    // What draws the old map on the shell's kept ground.
    private static readonly Regex GroundMarks = new("^(Paths?|Stamps?|Sprite Shapes|GritShapes?|Rocks?|RockShapes|CliffTrees?|TreeShapes?|Folliage|HighWay)$");

    // The least way of a collection's drones.
    private const float DroneFlight = 60f;

    // How far the ground goes on beyond the map's edge, as far as the rocks that close a map off reach, and how far the dark
    // beyond it.
    private const float OpenEdge = 10f;
    private const float Dark = 1000f;

    private static Sprite? _square;

    // The mission's objectives whose targets the layout places.
    private readonly IReadOnlyList<MissionObjective> _objectives =
        mission._objectives.Where(o => o != null && o.MissionObjectiveData != null && layout.Targets.ContainsKey(o.MissionObjectiveData.name)).ToList();

    private readonly Transform _root = new GameObject("MercHavoc map").transform;

    // The shell's own houses that stand for pieces of the layout.
    private readonly Dictionary<MapPiece, GameObject> _moved = new();

    /// <summary>What the layout names that the shell lacks or no unit is imported for, and the objectives it has too few places for.</summary>
    public IEnumerable<string> Missing() =>
        layout.Pieces.Select(p => p.Name).Concat(layout.Buildings.Select(b => b.Template)).Distinct().Where(n => shell.Find(n) == null).Select(n => $"piece '{n}'")
            .Concat(layout.Lines.Select(l => l.Name).Distinct().Where(n => shell.Line(n) == null).Select(n => $"line '{n}'"))
            .Concat(layout.Buildings.SelectMany(b => b.Tiles()).Distinct().Where(n => shell.Tile(n) == null).Select(n => $"tile '{n}'"))
            .Concat(layout.Rocks.Count > 0 && shell.Rock == null ? ["a rock"] : [])
            .Concat(layout.Imports.Keys.Where(n => PieceImports.Find(n) == null).Select(n => $"unit '{n}'"))
            .Concat(UnitWrecks.Missing(layout))
            .Concat(GroundLamps.Missing(layout))
            .Concat(_objectives.Where(o => TargetsOf(o).Count > PlacesOf(o).Count).Select(o => $"places for the targets of '{o.MissionObjectiveData.name}'"));

    /// <summary>
    ///     Builds the terrain: size, rocks, water, ground lines, pieces, painted buildings, wrecks, lamps and emplacements, but for those in the places
    ///     of <paramref name="guns" /> that work.
    /// </summary>
    public void BuildTerrain(IReadOnlyCollection<ContractSite> guns)
    {
        Clear();
        Resize();
        foreach (var rock in layout.Rocks)
        {
            var shape = Draw(shell.Rock!, rock.Id, rock.Points, rock.Round, true, null);
            shape.BakeCollider();
            if (!shape.autoUpdateCollider && shape.TryGetComponent<PolygonCollider2D>(out var polygon))
                polygon.SetPath(0, Enumerable.Range(0, shape.spline.GetPointCount()).Select(i => (Vector2)shape.spline.GetPosition(i)).ToArray());
        }

        if (shell.Rock != null)
            Surround(shell.Rock.GetComponent<SpriteShapeRenderer>());

        if (layout.Water.Count > 0)
        {
            var surface = new WaterSurface();
            foreach (var water in layout.Water)
                surface.Build(water, _root, layout.Width, layout.Height);
        }

        foreach (var line in layout.Lines)
            Draw(shell.Line(line.Name)!, line.Id, line.Points, line.Closed ? 0 : 1, line.Closed, line.Width);
        var pieces = layout.Pieces.Select(p => Place(shell.Find(p.Name)!, p)).ToList();
        Pave(layout.Buildings.Where(b => b.Template == MapShell.Ground).ToList());
        foreach (var building in layout.Buildings.Where(b => b.Template != MapShell.Ground))
            Paint(shell.Find(building.Template)!, building);
        foreach (var gun in layout.Guns.Where(g => !guns.Any(w => Numerics.Vector2.Distance(g.At(), new Numerics.Vector2((float)w.X, (float)w.Y)) < MapPicture.GunSize)))
            Stand(PieceImports.Find(gun.Name)!, gun);
        var lamps = layout.Lamps.Select(l => GroundLamps.Build(l, _root));
        UnitWrecks.CoverBulbs(layout.Wrecks.Select(w => UnitWrecks.Build(w, _root)).ToList(), pieces.Concat(lamps).ToList());

        // The game rebuilds destructible tilemaps' composites only after damage. What was moved has them already.
        var moved = new HashSet<Transform>(_moved.Values.Select(m => m.transform));
        foreach (var composite in _root.Cast<Transform>().Where(t => !moved.Contains(t)).SelectMany(t => t.GetComponentsInChildren<CompositeCollider2D>()))
            composite.GenerateGeometry();
    }

    /// <summary>
    ///     Puts the places of the map where the layout has them: sectors, player spawn, extraction, objective targets, the
    ///     escort's way, and <paramref name="convoy" /> as the way of a column (none when empty).
    /// </summary>
    public void SetPlaces(IReadOnlyList<Numerics.Vector2> convoy)
    {
        SetSectors();
        foreach (var spawner in Object.FindObjectsByType<MissionPlayerSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            spawner._spawnPoints = Markers(layout.Spawns, "Spawn");
            spawner._exitPoints = Markers(layout.Exits, "Exit");
        }

        foreach (var (target, place) in _objectives.SelectMany(o => TargetsOf(o).Zip(PlacesOf(o), (t, p) => (t, p))))
            Move(target, place);

        // A column takes the longest escort path of the scene, so the shell's own give way, and only an escort has the layout's.
        var escorts = mission._objectives.Any(o => o != null && (o.Targets ?? []).Any(t => t is EscortTarget));
        foreach (var controller in Object.FindObjectsByType<EscortController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            controller._escortPoints = escorts ? Markers(layout.Escort, "Escort point") : [];
        if (convoy.Count == 0)
            return;
        var host = new GameObject("Convoy");
        host.SetActive(false);
        host.transform.SetParent(_root);
        host.AddComponent<EscortController>()._escortPoints = Markers(convoy, "Convoy point");
    }

    /// <summary>Scans the pathfinding and lights the map.</summary>
    public void Finish()
    {
        Scan();
        foreach (var occluder in _root.GetComponentsInChildren<LightCollider2D>())
            occluder.Initialize();
        foreach (var occluder in _root.GetComponentsInChildren<LightTilemapCollider2D>().Where(o => o.enabled))
            occluder.Initialize();
        Light2D.ForceUpdateAll();
    }

    // What the mission switches off until its objectives start stands for the scan, with nothing of it working. Units aren't
    // obstacles.
    private void Scan()
    {
        var off = _objectives.Where(o => TargetsOf(o).All(t => UnitOf(t.Target) == null))
            .SelectMany(o => TargetsOf(o).Select(t => t.Target).Concat(o._objectiveObjects ?? [])).Where(o => o != null)
            .SelectMany(o => o.GetComponentsInParent<Transform>(true)).Select(t => t.gameObject).Where(o => !o.activeSelf).Distinct().ToList();
        var working = off.SelectMany(o => o.GetComponentsInChildren<Behaviour>(true)).Where(b => b != null && b.enabled && b is not Collider2D).Distinct().ToList();
        working.ForEach(b => b.enabled = false);
        off.ForEach(o => o.SetActive(true));
        try
        {
            Physics2D.SyncTransforms();
            AstarPath.active.Scan();
            // What the scene's objects changed as they loaded would be applied with the structures off.
            AstarPath.active.FlushGraphUpdates();
        }
        finally
        {
            off.ForEach(o => o.SetActive(false));
            working.ForEach(b => b.enabled = true);
        }
    }

    private static Unit? UnitOf(GameObject target) => target.GetComponentInParent<Unit>(true);

    private static IReadOnlyList<ObjectiveTarget> TargetsOf(MissionObjective objective) =>
        (objective.Targets ?? []).Where(t => t != null && t.Target != null).GroupBy(t => t.Target).Select(g => g.First()).ToList();

    private IReadOnlyList<MapPlace> PlacesOf(MissionObjective objective) => layout.Targets[objective.MissionObjectiveData.name];

    // The mission's objects that stand in the layout are kept: an objective counts a target that is switched off as destroyed.
    private void Clear()
    {
        var kept = _objectives.SelectMany(o => TargetsOf(o).Select(t => UnitOf(t.Target) is { } unit && unit != null ? unit.gameObject : t.Target).Concat(o._objectiveObjects ?? []))
            .Concat(mission._missionObjects ?? []).Where(o => o != null && o.transform.IsChildOf(shell.Root)).Select(o => o.transform).Distinct().ToList();
        foreach (var outermost in kept.Where(k => !kept.Any(other => other != k && k.IsChildOf(other))).ToList())
            outermost.SetParent(_root, true);
        foreach (var piece in layout.Pieces.Distinct())
            if (shell.Take(piece.Name) is { } house && house != null)
            {
                house.SetParent(_root, true);
                _moved[piece] = house.gameObject;
            }

        foreach (var group in shell.Root.Cast<Transform>().ToList())
            if (!ShellPieces.IsKept(group))
                group.gameObject.SetActive(false);
            else
                foreach (var mark in group.GetComponentsInChildren<Transform>(true).Where(t => GroundMarks.IsMatch(t.name) || (layout.ClearGround && IsPainted(t))).ToList())
                    mark.gameObject.SetActive(false);
        foreach (var loose in shell.Loose)
            loose.SetActive(false);
    }

    // Whether an object of the ground is painted on its texture, which is a sprite: streets are tilemaps and sprite shapes.
    private static bool IsPainted(Transform ground) => ground.GetComponent<TilemapRenderer>() != null || ground.GetComponent<SpriteShapeRenderer>() != null;

    // Takes the A* grids, the camera's bounds and the map's borders from the shell's size to the layout's.
    private void Resize()
    {
        var confiner = Object.FindAnyObjectByType<CinemachineConfiner2D>();
        if (confiner == null || confiner.m_BoundingShape2D is not PolygonCollider2D shape)
            throw new InvalidOperationException("The scene has no camera bounds.");

        var old = shape.bounds.size;
        shape.SetPath(0, new Vector2[] { new(0, 0), new(layout.Width, 0), new(layout.Width, layout.Height), new(0, layout.Height) }
            .Select(p => (Vector2)shape.transform.InverseTransformPoint(p)).ToArray());
        confiner.InvalidateCache();
        foreach (var grid in AstarPath.active.data.graphs.OfType<GridGraph>())
        {
            grid.center = new Vector3(layout.Width / 2f, layout.Height / 2f, 0);
            grid.SetDimensions(Mathf.CeilToInt(layout.Width / grid.nodeSize), Mathf.CeilToInt(layout.Height / grid.nodeSize), grid.nodeSize);
            // The grids close where the water is, as the map is built and wherever they are updated later.
            if (layout.Water.Count > 0)
                grid.collision.mask |= 1 << MapLayers.Water;
        }

        foreach (var border in shell.Root.Cast<Transform>().Where(ShellPieces.IsKept).SelectMany(g => g.GetComponentsInChildren<Transform>()).Where(t => t.name.StartsWith("MapBorder -", StringComparison.Ordinal)))
            if (border.name.StartsWith("MapBorder - East", StringComparison.OrdinalIgnoreCase))
                border.position += Vector3.right * (layout.Width - old.x);
            else if (border.name.StartsWith("MapBorder - North", StringComparison.OrdinalIgnoreCase))
                border.position += Vector3.up * (layout.Height - old.y);
    }

    // Covers the shell's ground around the map with black, drawn where the rocks are.
    private void Surround(Renderer rock)
    {
        if (_square == null)
            _square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero, 1);
        float width = layout.Width + 2 * OpenEdge, height = layout.Height + 2 * OpenEdge;
        foreach (var side in new Rect[]
                 {
                     new(-Dark, -Dark, width + 2 * Dark, Dark), new(-Dark, height, width + 2 * Dark, Dark),
                     new(-Dark, 0, Dark, height), new(width, 0, Dark, height)
                 })
        {
            var cover = new GameObject("Beyond the map").AddComponent<SpriteRenderer>();
            cover.transform.SetParent(_root);
            cover.transform.position = side.position - Vector2.one * OpenEdge;
            cover.transform.localScale = new Vector3(side.width, side.height, 1);
            (cover.sprite, cover.color) = (_square, Color.black);
            (cover.sortingLayerID, cover.sortingOrder) = (rock.sortingLayerID, rock.sortingOrder);
        }
    }

    private SpriteShapeController Draw(GameObject template, string id, IReadOnlyList<Numerics.Vector2> outline, float round, bool closed, float? width)
    {
        var points = outline.Select(p => new Vector2(p.X, p.Y)).ToList();
        var centre = points.Aggregate(Vector2.zero, (a, b) => a + b) / points.Count;
        var copy = Object.Instantiate(template, centre, Quaternion.identity, _root);
        copy.name = id;
        copy.transform.localScale = Vector3.one;
        foreach (Transform child in copy.transform)
            child.gameObject.SetActive(false);
        if (copy.GetComponent("SpriteShapeGeometryCache") is { } cache && cache != null)
            Object.DestroyImmediate(cache);
        copy.SetActive(true);

        var shape = copy.GetComponent<SpriteShapeController>();
        var spline = shape.spline;
        spline.Clear();
        spline.isOpenEnded = !closed;
        var bounds = new Bounds(points[0] - centre, Vector3.zero);
        for (var i = 0; i < points.Count; i++)
        {
            spline.InsertPointAt(i, points[i] - centre);
            bounds.Encapsulate(points[i] - centre);
            if (width is { } w)
                spline.SetHeight(i, w);
            if (round <= 0 || (!closed && (i == 0 || i == points.Count - 1)))
                continue;
            var tangent = (points[(i + 1) % points.Count] - points[(i + points.Count - 1) % points.Count]) / 6 * round;
            spline.SetTangentMode(i, ShapeTangentMode.Continuous);
            spline.SetRightTangent(i, tangent);
            spline.SetLeftTangent(i, -tangent);
        }

        shape.RefreshSpriteShape();
        shape.BakeMesh().Complete();
        // A shape that hasn't been drawn keeps its template's bounds, and is culled by them.
        bounds.Expand(10);
        shape.spriteShapeRenderer.SetLocalAABB(bounds);
        return shape;
    }

    private GameObject Place(ShellPieces.Piece template, MapPiece piece)
    {
        var rotation = Quaternion.Euler(0, 0, piece.Rotation);
        var at = new Vector3(piece.X, piece.Y) - rotation * template.Centre * piece.Scale;
        if (_moved.TryGetValue(piece, out var placed))
        {
            placed.transform.SetPositionAndRotation(at, rotation);
            Settle(placed);
        }
        else
            placed = Object.Instantiate(template.Source, at, rotation, _root);
        placed.name = piece.Id.Length > 0 ? piece.Id : piece.Name;
        placed.transform.localScale = template.Source.transform.lossyScale * piece.Scale;
        placed.SetActive(true);
        return placed;
    }

    // An obstacle that finds itself away from where it was switched on updates the graphs by itself from then on.
    private static void Settle(GameObject moved)
    {
        foreach (var obstacle in moved.GetComponentsInChildren<DynamicObstaclePathfindingUpdater>(true))
            obstacle._startPosition = obstacle.transform.position;
    }

    // Paints the shell's own ground anew, each floor over those before it.
    private void Pave(IReadOnlyList<MapBuilding> floors)
    {
        if (floors.Count == 0)
            return;
        var ground = shell.Ground!;
        var cells = new Dictionary<Vector3Int, TileBase>();
        foreach (var floor in floors)
        foreach (var (x, y, tile) in floor.Paved(ground.layoutGrid.cellSize.x))
            cells[new Vector3Int(x, y)] = shell.Tile(tile)!;
        ground.ClearAllTiles();
        ground.SetTiles(cells.Keys.ToArray(), cells.Values.ToArray());
        ground.gameObject.SetActive(true);
    }

    // A copy of the template with its tilemaps painted anew.
    private void Paint(ShellPieces.Piece template, MapBuilding building)
    {
        var extent = new Vector2(building.Extent().X, building.Extent().Y);
        var copy = Object.Instantiate(template.Source, Vector3.zero, Quaternion.identity, _root);
        copy.name = building.Id;
        // A grid that was never active reports a cell size of 1 whatever it is.
        copy.SetActive(true);
        foreach (var tilemap in copy.GetComponentsInChildren<Tilemap>(true))
        {
            tilemap.ClearAllTiles();
            // A tilemap that is switched off has no grid.
            if (tilemap.layoutGrid == null)
                continue;
            var kind = tilemap.name.StartsWith("Walls", StringComparison.Ordinal) ? "wall" : tilemap.name.StartsWith("Windows", StringComparison.Ordinal) ? "window" : "floor";
            var size = tilemap.layoutGrid.cellSize.x * tilemap.transform.lossyScale.x;
            var cells = new List<Vector3Int>();
            var tiles = new List<TileBase>();
            for (var y = 0; y * size + size / 2 < extent.y; y++)
                for (var x = 0; x * size + size / 2 < extent.x; x++)
                    if (building.Tile(kind, x * size + size / 2, y * size + size / 2) is { } tile)
                    {
                        cells.Add(new Vector3Int(x, y));
                        tiles.Add(shell.Tile(tile)!);
                    }

            tilemap.SetTiles(cells.ToArray(), tiles.ToArray());
            tilemap.CompressBounds();
            if (tilemap.TryGetComponent<TilemapCollider2D>(out var collider))
                collider.ProcessTilemapChanges();
        }

        // Without tiles, walls and windows would still have their colliders and effects.
        foreach (var unpainted in copy.GetComponentsInChildren<DestructibleTilemap>().Where(d => d.GetComponentsInChildren<Tilemap>(true).All(t => t.GetUsedTilesCount() == 0)))
            unpainted.gameObject.SetActive(false);
        // What else the template has stands for its own walls.
        foreach (Transform child in copy.transform)
            if (child.name != "Content" && child.GetComponentInChildren<Tilemap>(true) == null)
                child.gameObject.SetActive(false);
        foreach (var sprite in copy.GetComponentsInChildren<SpriteRenderer>(true))
            sprite.gameObject.SetActive(false);
        // Some templates draw their floor with a sprite shape.
        foreach (var shape in copy.GetComponentsInChildren<SpriteShapeRenderer>(true))
            shape.gameObject.SetActive(false);
        foreach (var update in copy.GetComponentsInChildren<GraphUpdateScene>(true))
            update.points = [Vector3.zero, new Vector3(extent.x, 0), extent, new Vector3(0, extent.y)];

        var rotation = Quaternion.Euler(0, 0, building.Rotation);
        copy.transform.SetPositionAndRotation(new Vector3(building.X, building.Y) - rotation * (extent / 2), rotation);
    }

    // What the unit shows and something solid in its place: nothing of it works, sees or can be destroyed.
    private void Stand(GameObject unit, MapPiece gun)
    {
        var body = new GameObject(gun.Id).transform;
        body.SetParent(_root);
        body.position = new Vector2(gun.X, gun.Y);
        body.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one * MapPicture.GunSize;
        foreach (var source in unit.GetComponentsInChildren<SpriteRenderer>(true).Where(s => s.enabled && s.sprite != null && UnitWrecks.IsOn(s.transform, unit.transform)))
        {
            var sprite = new GameObject(source.name).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(body);
            sprite.transform.SetLocalPositionAndRotation(unit.transform.InverseTransformPoint(source.transform.position),
                Quaternion.Inverse(unit.transform.rotation) * source.transform.rotation);
            sprite.transform.localScale = source.transform.lossyScale;
            (sprite.sprite, sprite.sharedMaterial, sprite.color) = (source.sprite, source.sharedMaterial, source.color);
            (sprite.sortingLayerID, sprite.sortingOrder) = (source.sortingLayerID, source.sortingOrder);
            (sprite.flipX, sprite.flipY) = (source.flipX, source.flipY);
        }

        body.rotation = Quaternion.Euler(0, 0, gun.Rotation);
    }

    private void SetSectors()
    {
        var command = Object.FindAnyObjectByType<AICommand>();
        var existing = command == null ? [] : command.GetComponentsInChildren<AICommandSector>(true).ToList();
        if (command == null || existing.Count == 0)
            throw new InvalidOperationException("The scene has no sectors.");
        var sectors = new List<AICommandSector>();
        foreach (var (plan, i) in layout.Sectors.Select((s, i) => (s, i)))
        {
            var sector = i < existing.Count ? existing[i] : Object.Instantiate(existing[0], existing[0].transform.parent);
            sectors.Add(sector);
            sector.name = plan.Name;
            sector.SectorPriority = plan.Priority;
            sector.transform.SetPositionAndRotation(ToUnity(plan.Defend[0]), Quaternion.identity);
            sector._sectorSpawnPoints = Points(sector, sector.GetComponentsInChildren<SectorSpawnPoint>(true), plan.Spawn);
            sector._sectorDefendPoints = Points(sector, sector.GetComponentsInChildren<SectorDefensePoint>(true), plan.Defend);
            foreach (var area in sector.GetComponentsInChildren<SectorCollider>(true).Select(c => c.GetComponent<PolygonCollider2D>()).Where(c => c != null))
            {
                area.pathCount = 1;
                area.SetPath(0, plan.Area.Select(p => (Vector2)area.transform.InverseTransformPoint(ToUnity(p)) - area.offset).ToArray());
            }
        }

        foreach (var spare in existing.Skip(sectors.Count))
            spare.gameObject.SetActive(false);
        foreach (var (sector, plan) in sectors.Zip(layout.Sectors, (s, p) => (s, p)))
            sector._connectedSectors = plan.Connected.Select(n => sectors.First(s => s.name == n)).ToArray();
        command._sectors = sectors;

        // The shell's wave areas stand on the old map.
        foreach (var waves in Object.FindObjectsByType<AICommandWaves>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            waves._spawnAreas.Clear();
            foreach (var area in waves.GetComponentsInChildren<WaveSpawnArea>(true))
                area.gameObject.SetActive(false);
        }
    }

    private static List<T> Points<T>(AICommandSector sector, T[] existing, IReadOnlyList<Numerics.Vector2> places) where T : MonoBehaviour
    {
        if (existing.Length == 0)
            throw new InvalidOperationException($"Sector '{sector.name}' of the scene has no {typeof(T).Name}.");
        var points = new List<T>();
        for (var i = 0; i < places.Count; i++)
        {
            var point = i < existing.Length ? existing[i] : Object.Instantiate(existing[0], sector.transform);
            point.gameObject.SetActive(true);
            point.transform.position = ToUnity(places[i]);
            points.Add(point);
        }

        foreach (var spare in existing.Skip(places.Count))
            spare.gameObject.SetActive(false);
        return points;
    }

    // A unit is moved as a whole: its target is the part of it that is destroyed. So is a collection, whose target is the
    // marked point among its crates. Its drones fly along the grids, so they come from and leave to the nearest entry that
    // isn't beside it.
    private void Move(ObjectiveTarget target, MapPlace place)
    {
        var at = ToUnity(place.At());
        var unit = UnitOf(target.Target);
        var moved = unit != null ? unit.transform : target is DroneCollectTarget ? target.transform : target.Target.transform;
        moved.SetPositionAndRotation(at, Quaternion.Euler(0, 0, place.Rotation));
        Settle(moved.gameObject);
        if (target is not DroneCollectTarget collection)
            return;
        collection._droneSpawnPoint.position = collection._droneExitPoint.position = layout.Sectors.SelectMany(s => s.Spawn).Concat(layout.Exits)
            .Select(ToUnity).OrderBy(e => Vector2.Distance(e, at) < DroneFlight).ThenBy(e => Vector2.Distance(e, at)).First();
    }

    private Transform[] Markers(IReadOnlyList<Numerics.Vector2> places, string name) => places.Select(p =>
    {
        var marker = new GameObject(name).transform;
        marker.SetParent(_root);
        marker.position = ToUnity(p);
        return marker;
    }).ToArray();

    private static Vector3 ToUnity(Numerics.Vector2 point) => new(point.X, point.Y);
}
