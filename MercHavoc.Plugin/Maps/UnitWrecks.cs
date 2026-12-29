using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FunkyCode;
using MercHavoc.Common.Gui;
using MercHavoc.Core.Maps;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Maps;

/// <summary>
///     Builds the wrecks of layouts (<see cref="MapWreck" />) from the sprites of the chassis's prefab, burnt
///     (<see cref="Soot" />). Nothing of the unit itself is copied, so a wreck doesn't work, move or glow. Burnt sprites are kept for
///     the session.
/// </summary>
internal static class UnitWrecks
{
    // The game's vehicle assets are named "V - <chassis>".
    private const string AssetPrefix = "V - ";

    // What a sprite is as wide and long as to be solid: smaller ones are legs, wheels and fittings.
    private const float SolidSize = 1.2f;

    // Marks, lamps and glowing parts.
    private static readonly Regex Unlit = new("Energy|Light|Glow|Indicator|Triangle|Flash", RegexOptions.IgnoreCase);

    private static readonly Dictionary<(Sprite, int, float), Sprite> Burnt = new();

    /// <summary>What the layout's wrecks name that the game lacks.</summary>
    public static IEnumerable<string> Missing(MapLayout layout) => layout.Wrecks.SelectMany(wreck =>
    {
        var unit = Find(wreck.Unit);
        return unit == null
            ? [$"unit '{wreck.Unit}'"]
            : wreck.Without.Concat(wreck.Moved.Select(m => m.Part)).Where(p => Part(unit, p) == null).Select(p => $"part '{p}' of unit '{wreck.Unit}'");
    }).Distinct();

    /// <summary>The prefab of a chassis the game ships, or null.</summary>
    public static GameObject? Find(string unit) => GameItems.Load().All.OfType<VehicleItemData>()
        .Where(v => v.name == AssetPrefix + unit && GameContent.IsVanilla(v)).Select(v => v.ItemPrefab).FirstOrDefault(p => p != null);

    /// <summary>The names a layout can use for the parts of <paramref name="unit" />: of the objects that hold sprites and share their name with no other.</summary>
    public static IEnumerable<string> Parts(GameObject unit)
    {
        var shown = Shown(unit).ToList();
        return unit.GetComponentsInChildren<Transform>(true).Where(t => t != unit.transform && shown.Any(s => s.transform.IsChildOf(t)))
            .GroupBy(t => t.name).Where(g => g.Count() == 1).Select(g => g.Key);
    }

    /// <summary>The length and width of the solid parts of a whole wreck of <paramref name="unit" />, around its pivot.</summary>
    public static Vector2 Size(GameObject unit)
    {
        var size = Vector2.zero;
        foreach (var sprite in Shown(unit).Where(IsLarge))
            foreach (var point in Outlines(sprite.sprite).SelectMany(o => o))
            {
                var at = unit.transform.InverseTransformPoint(sprite.transform.TransformPoint(point));
                size = Vector2.Max(size, new Vector2(Mathf.Abs(at.x), Mathf.Abs(at.y)) * 2);
            }

        return size;
    }

    /// <summary>Builds <paramref name="wreck" /> under <paramref name="parent" />.</summary>
    public static Transform Build(MapWreck wreck, Transform parent)
    {
        var unit = Find(wreck.Unit)!;
        var body = new GameObject(wreck.Id).transform;
        body.SetParent(parent);
        var group = body.gameObject.AddComponent<SortingGroup>();
        group.sortingLayerName = "Objects";

        var without = wreck.Without.Select(p => Part(unit, p)!).ToList();
        var moved = wreck.Moved.Select(m => (Part: Part(unit, m.Part)!, Move: m)).ToList();
        ColorUtility.TryParseHtmlString(wreck.Tint, out var tint);
        var order = 0;
        foreach (var source in Shown(unit).Where(s => !without.Any(w => s.transform.IsChildOf(w))).OrderBy(s => Order(s, unit.transform), Comparer<IReadOnlyList<int>>.Create(Compare)))
        {
            var sprite = new GameObject(source.name).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(body);
            var at = unit.transform.InverseTransformPoint(source.transform.position);
            var turn = Quaternion.Inverse(unit.transform.rotation) * source.transform.rotation;
            foreach (var (part, move) in moved.Where(m => source.transform.IsChildOf(m.Part)))
            {
                var pivot = unit.transform.InverseTransformPoint(part.position);
                var by = Quaternion.Euler(0, 0, move.Rotation);
                at = pivot + by * (at - pivot) + new Vector3(move.X, move.Y);
                turn = by * turn;
            }

            sprite.transform.SetLocalPositionAndRotation(new Vector3(at.x, at.y), turn);
            sprite.transform.localScale = source.transform.lossyScale;
            (sprite.sharedMaterial, sprite.flipX, sprite.flipY) = (source.sharedMaterial, source.flipX, source.flipY);
            sprite.sprite = Burn(source.sprite, Seed($"{wreck.Id} {order}"), wreck.Burn);
            (sprite.drawMode, sprite.size) = (source.drawMode, source.size);
            // A sprite that can't be burnt is dark all over.
            sprite.color = source.color * tint * (sprite.sprite == source.sprite ? Color.Lerp(Color.white, new Color(0.35f, 0.32f, 0.3f), wreck.Burn) : Color.white);
            (sprite.sortingLayerID, sprite.sortingOrder) = (group.sortingLayerID, order++);
            if (IsLarge(source))
                Harden(sprite, source.sprite);
        }

        body.SetPositionAndRotation(new Vector3(wreck.X, wreck.Y), Quaternion.Euler(0, 0, wreck.Rotation));
        return body;
    }

    /// <summary>
    ///     Switches off the bulbs of <paramref name="pieces" /> that lie under a hull of <paramref name="wrecks" />, where they would
    ///     show through its openings; their light stays.
    /// </summary>
    public static void CoverBulbs(IReadOnlyList<Transform> wrecks, IEnumerable<GameObject> pieces)
    {
        var hulls = wrecks.SelectMany(w => w.GetComponentsInChildren<PolygonCollider2D>()).Select(c => c.GetComponent<SpriteRenderer>()).ToList();
        foreach (var bulb in pieces.SelectMany(p => p.GetComponentsInChildren<SpriteRenderer>(true)).Where(s => Unlit.IsMatch(s.name)))
            if (hulls.Any(h => h.sprite.bounds.Contains((Vector2)h.transform.InverseTransformPoint(bulb.transform.position))))
                bulb.enabled = false;
    }

    // Stops shots, sight, units and light in the shape of the sprite.
    private static void Harden(SpriteRenderer sprite, Sprite shape)
    {
        var collider = sprite.gameObject.AddComponent<PolygonCollider2D>();
        var outlines = Outlines(shape).ToList();
        collider.pathCount = outlines.Count;
        for (var i = 0; i < outlines.Count; i++)
            collider.SetPath(i, outlines[i]);
        var occluder = sprite.gameObject.AddComponent<LightCollider2D>();
        // The mask keeps the wreck itself out of the shadow it casts.
        (occluder.shadowType, occluder.maskType) = (LightCollider2D.ShadowType.Collider2D, LightCollider2D.MaskType.Collider2D);
    }

    private static IEnumerable<List<Vector2>> Outlines(Sprite sprite) => Enumerable.Range(0, sprite.GetPhysicsShapeCount()).Select(i =>
    {
        var points = new List<Vector2>();
        sprite.GetPhysicsShape(i, points);
        return points;
    });

    private static Transform? Part(GameObject unit, string name)
    {
        var shown = Shown(unit).ToList();
        return unit.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name && shown.Any(s => s.transform.IsChildOf(t)));
    }

    private static IEnumerable<SpriteRenderer> Shown(GameObject unit) => unit.GetComponentsInChildren<SpriteRenderer>(true)
        .Where(s => s.enabled && s.sprite != null && s.sortingLayerName != "UI" && !Unlit.IsMatch(s.name) && !Unlit.IsMatch(s.sprite.name) && IsOn(s.transform, unit.transform));

    /// <summary>Whether an object is switched on within its unit, which can itself be switched off.</summary>
    internal static bool IsOn(Transform t, Transform unit)
    {
        for (; t != null && t != unit; t = t.parent)
            if (!t.gameObject.activeSelf)
                return false;
        return true;
    }

    private static bool IsLarge(SpriteRenderer sprite)
    {
        var points = Outlines(sprite.sprite).SelectMany(o => o).ToList();
        if (points.Count == 0)
            return false;
        var size = Vector2.Scale(points.Aggregate(Vector2.Max) - points.Aggregate(Vector2.Min), sprite.transform.lossyScale);
        return Mathf.Min(Mathf.Abs(size.x), Mathf.Abs(size.y)) >= SolidSize;
    }

    // The layer and order of each sorting group the sprite is in, from the outermost, then its own.
    private static IReadOnlyList<int> Order(SpriteRenderer sprite, Transform unit) => sprite.GetComponentsInParent<SortingGroup>(true)
        .Where(g => g.enabled && g.transform.IsChildOf(unit)).Reverse()
        .SelectMany(g => new[] { SortingLayer.GetLayerValueFromID(g.sortingLayerID), g.sortingOrder })
        .Concat([SortingLayer.GetLayerValueFromID(sprite.sortingLayerID), sprite.sortingOrder]).ToList();

    private static int Compare(IReadOnlyList<int> a, IReadOnlyList<int> b) =>
        a.Zip(b, (x, y) => x.CompareTo(y)).FirstOrDefault(c => c != 0);

    private static Sprite Burn(Sprite sprite, int seed, float burn)
    {
        if (Burnt.TryGetValue((sprite, seed, burn), out var burnt) && burnt != null)
            return burnt;
        if (SpritePixels.Read(sprite) is not { } pixels)
            return sprite;
        burnt = SpritePixels.Create(sprite, Soot.Burn(pixels, (int)sprite.rect.width, (int)sprite.rect.height, burn, seed), $"{sprite.name} burnt");
        burnt.hideFlags = burnt.texture.hideFlags = HideFlags.HideAndDontSave;
        return Burnt[(sprite, seed, burn)] = burnt;
    }

    // The same in every session, unlike a string's own hash.
    private static int Seed(string text) => text.Aggregate(17, (hash, c) => unchecked(hash * 31 + c));
}
