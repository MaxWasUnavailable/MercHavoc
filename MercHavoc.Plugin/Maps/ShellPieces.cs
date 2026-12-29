using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Destructible;
using MercHavoc.Core.Maps;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.U2D;

namespace MercHavoc.Plugin.Maps;

/// <summary>The objects of a loaded map scene that a layout can place copies of (<see cref="MapShell" />), by the names layouts use.</summary>
internal sealed class ShellPieces
{
    // What a scene's layout keeps when a map is built in it; its ground keeps its texture.
    private static readonly string[] KeptGroups = ["Map Borders", "MapBorders", "DefaultBorders", "WindZone", "Ground", "NewGround", "Lighting"];

    // The end of the names of numbered copies.
    private static readonly Regex Number = new(@"(\s*\(\d+\)|_\d+|\s+\d+|\(Clone\))+$");
    private static readonly Regex FlatName = new("^(Stamp_|Decal_|HazardStripes|FloorLight)");
    private static readonly Regex DressingName = new("^(LeaveGroupSpawner_|SmallLandingZone)");
    private static readonly Regex LooseName = new("^(Megacity_Vehicles_|Sign_)");

    // A town's stretches of road and rows of parking bays.
    private static readonly Regex StreetName = new("^(Road_City_[0-9]|City_ParkingLot)");

    // A city's houses and walls.
    private static readonly Regex CityName = new("^(Destructible_MegaCity_|City_Building_)");

    // The objects that hold a city's paved ground.
    private static readonly string[] GroundNames = [MapShell.Ground, "GroundGrid"];

    // Sprites wider than this are the ground's, not a piece's.
    private const float GroundWidth = 120f;

    private readonly Dictionary<string, List<Transform>> _pieces = new();
    private readonly Dictionary<string, GameObject> _lines = new();
    private readonly Dictionary<string, Piece?> _measured = new();
    private readonly Dictionary<string, Queue<Transform>> _spare = new();
    private readonly Lazy<Dictionary<string, TileBase>> _tiles;

    public ShellPieces(Scene scene)
    {
        Root = scene.GetRootGameObjects().Where(g => g.activeSelf).Select(g => g.transform)
            .OrderByDescending(t => t.GetComponentsInChildren<DestructibleTilemap>(true).Length)
            .ThenByDescending(t => t.GetComponentsInChildren<SpriteShapeController>(true).Length).First();
        var shapes = Root.GetComponentsInChildren<SpriteShapeController>(true);
        // A shape with cached geometry draws that instead of its points.
        Rock = shapes.Where(s => s.name.StartsWith("RockShape", StringComparison.Ordinal) && s.GetComponent<PolygonCollider2D>() != null)
            .OrderBy(s => s.GetComponent("SpriteShapeGeometryCache") == null ? 0 : 1).FirstOrDefault()?.gameObject;
        Loose = scene.GetRootGameObjects().Where(g => LooseName.IsMatch(g.name)).ToList();
        _tiles = new Lazy<Dictionary<string, TileBase>>(Tiles);
        AddBuildings();
        AddProps();
        AddLines(shapes);
        Ground = Root.Cast<Transform>().Where(t => GroundNames.Contains(t.name)).Select(t => t.GetComponentInChildren<Tilemap>(true)).FirstOrDefault(t => t != null);
        if (Ground != null)
            Add(MapShell.Ground, Ground.transform.parent);
    }

    /// <summary>The paved ground of a city (<see cref="MapShell.Ground" />), or null when the scene has none.</summary>
    public Tilemap? Ground { get; }

    /// <summary>The scene's terrain: the root of its map.</summary>
    public Transform Root { get; }

    /// <summary>The rock layouts draw rocks with, or null when the scene has none.</summary>
    public GameObject? Rock { get; }

    /// <summary>The scene's parked cabs and signs that stand beside <see cref="Root" /> instead of in it.</summary>
    public IReadOnlyList<GameObject> Loose { get; }

    /// <summary>The groups of <see cref="Root" /> a built map keeps.</summary>
    public static bool IsKept(Transform group) => KeptGroups.Any(k => group.name.StartsWith(k, StringComparison.Ordinal));

    /// <summary>The names of the pieces, for authoring.</summary>
    public IEnumerable<string> PieceNames => _pieces.Keys.Where(name => Find(name) != null);

    /// <summary>The names of the lines, for authoring.</summary>
    public IEnumerable<string> LineNames => _lines.Keys;

    /// <summary>The names of the tiles, for authoring.</summary>
    public IEnumerable<string> TileNames => _tiles.Value.Keys;

    /// <summary>The piece of the name, or null.</summary>
    public Piece? Find(string name)
    {
        if (!_measured.TryGetValue(name, out var piece))
            _measured[name] = piece = _pieces.TryGetValue(name, out var found) ? found.Select(t => Measure(name, t)).FirstOrDefault(p => p != null) : null;
        return piece;
    }

    /// <summary>
    ///     A house or wall of a city that takes the same ground as the piece of the name, to be moved instead of copied; each is given
    ///     once, and none that was taken out of <see cref="Root" /> before. Null when there is none left.
    /// </summary>
    public Transform? Take(string name)
    {
        if (Find(name) is not { } piece)
            return null;
        if (!_spare.TryGetValue(name, out var spare))
            _spare[name] = spare = new Queue<Transform>(_pieces[name].Where(t => CityName.IsMatch(name) && t.gameObject != piece.Source && t.gameObject.activeInHierarchy &&
                                                                               t.IsChildOf(Root) && AreAlike(t, piece.Source.transform)));
        return spare.Count > 0 ? spare.Dequeue() : null;
    }

    /// <summary>The ground line of the name, or null.</summary>
    public GameObject? Line(string name) => _lines.TryGetValue(name, out var line) ? line : null;

    /// <summary>The tile of the name, or null.</summary>
    public TileBase? Tile(string name) => _tiles.Value.TryGetValue(name, out var tile) ? tile : null;

    // The tiles the scene's own tilemaps are painted with.
    private Dictionary<string, TileBase> Tiles()
    {
        var tiles = new Dictionary<string, TileBase>();
        foreach (var tilemap in Root.GetComponentsInChildren<Tilemap>(true))
        {
            var used = new TileBase[tilemap.GetUsedTilesCount()];
            tilemap.GetUsedTilesNonAlloc(used);
            foreach (var tile in used)
                if (tile != null && !tiles.ContainsKey(tile.name))
                    tiles[tile.name] = tile;
        }

        return tiles;
    }

    private void AddBuildings()
    {
        var buildings = Root.GetComponentsInChildren<DestructibleTilemap>(true).Select(d => Outermost(d.transform)).Distinct()
            .OrderBy(t => IsGroup(t.parent)).ThenBy(PathOf, StringComparer.Ordinal).ThenBy(t => t.position.x).ThenBy(t => t.position.y);
        foreach (var building in buildings)
            Add(building);
    }

    private void AddProps()
    {
        var all = Root.GetComponentsInChildren<Transform>(true);
        foreach (var prop in all.Where(t => t.name.StartsWith("O_", StringComparison.Ordinal) && t.GetComponentInChildren<Collider2D>(true) != null))
            Add(prop);
        foreach (var group in Root.Cast<Transform>().Where(t => !IsKept(t) && t.name != "RockShapes"))
            Add(group);
        foreach (var sprite in Root.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.sprite != null))
        {
            var name = sprite.sprite.name;
            if (name.StartsWith("TerrainNoise", StringComparison.Ordinal))
                Add($"Stamp_{sprite.transform.parent.name}_{sprite.sprite.bounds.size.x:0}", sprite.transform);
            else if (name.StartsWith("Decal_", StringComparison.Ordinal) || name.StartsWith("HazardStripes", StringComparison.Ordinal))
                Add(name, sprite.transform);
            else if (Prop(sprite.transform) is { } prop)
                Add(name, prop);
        }

        foreach (var light in all.Where(t => t.name.StartsWith("FloorLight", StringComparison.Ordinal)))
            Add(light);
        foreach (var dressing in all.Where(t => DressingName.IsMatch(t.name) || StreetName.IsMatch(t.name)))
            Add(dressing);
        foreach (var loose in Loose)
            Add(loose.transform);
    }

    private void AddLines(IEnumerable<SpriteShapeController> shapes)
    {
        foreach (var shape in shapes)
        {
            var name = shape.spline.isOpenEnded
                ? shape.spline.GetPointCount() > 1 ? LineName(shape) : null
                : shape.name.StartsWith("Line Shape", StringComparison.Ordinal) ? "Outline_" + shape.transform.parent.name : null;
            if (name != null && !_lines.ContainsKey(name))
                _lines[name] = shape.gameObject;
        }

        // A city's sidewalks, squares and hazard stripes go by the profile they are filled with.
        foreach (var shape in Root.Cast<Transform>().Where(t => t.name == "Ground").SelectMany(t => t.GetComponentsInChildren<SpriteShapeController>(true)))
            if (!shape.spline.isOpenEnded && shape.spriteShape != null && shape.spriteShape.fillTexture != null && !_lines.ContainsKey(shape.spriteShape.name))
                _lines[shape.spriteShape.name] = shape.gameObject;
    }

    // Tracks go by their name, painted lines by name or profile and colour.
    private static string LineName(SpriteShapeController shape)
    {
        var named = Number.Replace(shape.name, "");
        if (shape.name.StartsWith("Path1_", StringComparison.Ordinal))
            return named;
        var kind = shape.name.StartsWith("RoadLine", StringComparison.Ordinal) ? named : shape.spriteShape == null ? "" : shape.spriteShape.name;
        return $"{kind}#{ColorUtility.ToHtmlStringRGB(shape.spriteShapeRenderer.color)}";
    }

    private void Add(Transform t) => Add(Number.Replace(t.name, ""), t);

    private void Add(string name, Transform t)
    {
        if (!_pieces.TryGetValue(name, out var found))
            _pieces[name] = found = [];
        found.Add(t);
    }

    // The highest ancestor named as a building; a tilemap that has none stands for itself.
    private static Transform Outermost(Transform transform)
    {
        var found = transform;
        for (var t = transform; t != null; t = t.parent)
            if (t.name != "Buildings" && !IsGroup(t) && (t.name.Contains("Building") || t.name.StartsWith("Destructible_", StringComparison.Ordinal) ||
                                          t.name.StartsWith("Industrial_Wall", StringComparison.Ordinal) || t.name.StartsWith("City_", StringComparison.Ordinal)))
                found = t;
        return found;
    }

    // A block of buildings within the scene's own group of them, such as "Buildings_12" or "AngledBuildings".
    private static bool IsGroup(Transform? t) => t != null && t.name != "Buildings" && Number.Replace(t.name, "").EndsWith("Buildings", StringComparison.Ordinal);

    private static Transform? Prop(Transform t)
    {
        for (var at = t; at != null; at = at.parent)
            if (at.name.StartsWith("O_", StringComparison.Ordinal) || at.name.StartsWith("Obj_", StringComparison.Ordinal))
                return at;
        return null;
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : $"{PathOf(t.parent)}/{t.name}";

    private static Piece? Measure(string name, Transform t)
    {
        if (FlatName.IsMatch(name))
            return new Piece(t.gameObject, Vector3.zero);
        if (BoundsOf(t) is not { } bounds)
            return null;
        var centre = Quaternion.Inverse(t.rotation) * (bounds.center - t.position);
        centre.z = 0;
        return new Piece(t.gameObject, centre);
    }

    // True when the tilemaps of two houses cover the same ground around their pivots, however the houses stand.
    private static bool AreAlike(Transform a, Transform b)
    {
        var (first, second) = (Corners(a), Corners(b));
        return first.Count == second.Count && first.Zip(second, (p, q) => Vector2.Distance(p, q) < 0.1f).All(near => near);
    }

    private static List<Vector2> Corners(Transform house) => house.GetComponentsInChildren<Tilemap>(true).SelectMany(tilemap =>
    {
        tilemap.CompressBounds();
        return new[] { tilemap.cellBounds.min, tilemap.cellBounds.max }.Select(c => (Vector2)house.InverseTransformPoint(tilemap.CellToWorld(c)));
    }).ToList();

    // Renderers that haven't been drawn yet have no bounds, so tilemaps and sprite shapes are measured by their cells and points.
    private static Bounds? BoundsOf(Transform t)
    {
        Bounds? bounds = null;
        void Add(Vector3 p)
        {
            p.z = 0;
            var b = bounds ?? new Bounds(p, Vector3.zero);
            b.Encapsulate(p);
            bounds = b;
        }

        foreach (var tilemap in t.GetComponentsInChildren<Tilemap>(true))
        {
            tilemap.CompressBounds();
            var c = tilemap.cellBounds;
            if (c.size.x * c.size.y == 0)
                continue;
            foreach (var x in new[] { c.xMin, c.xMax })
                foreach (var y in new[] { c.yMin, c.yMax })
                    Add(tilemap.CellToWorld(new Vector3Int(x, y)));
        }

        foreach (var sprite in t.GetComponentsInChildren<SpriteRenderer>(true))
            if (sprite.sprite != null && sprite.sortingLayerName != "Lights" && sprite.bounds.size.x < GroundWidth)
            {
                Add(sprite.bounds.min);
                Add(sprite.bounds.max);
            }

        foreach (var shape in t.GetComponentsInChildren<SpriteShapeController>())
            for (var i = 0; i < shape.spline.GetPointCount(); i++)
                Add(shape.transform.TransformPoint(shape.spline.GetPosition(i)));
        return bounds;
    }

    /// <summary>An object of the shell.</summary>
    /// <param name="source">The object.</param>
    /// <param name="centre">The centre of what it shows, from its pivot and unturned.</param>
    internal sealed class Piece(GameObject source, Vector3 centre)
    {
        public GameObject Source { get; } = source;
        public Vector3 Centre { get; } = centre;
    }
}
