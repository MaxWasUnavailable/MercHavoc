using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MercHavoc.Common.Units;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Allies.Sides;

/// <summary>
///     Moves a unit hierarchy to the other side (<see cref="UnitSides.SwapLayer" />, <see cref="UnitSides.SwapMask" />) on
///     every object and in every serialized <see cref="LayerMask" /> of the game's components. The prefabs a unit spawns
///     at runtime (projectiles, their explosions and sub-munitions) are referenced from the same components, so each
///     referenced prefab asset that carries a side is replaced by a flipped template clone kept under
///     <see cref="Templates" />, an inactive object: an active template would be a live projectile that flies off and
///     destroys itself.
/// </summary>
internal sealed class SideFlip
{
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly Assembly GameAssembly = typeof(HitHandler).Assembly;

    private readonly Dictionary<GameObject, GameObject> _flippedPrefabs = new();
    private readonly Dictionary<GameObject, bool> _needsFlip = new();

    /// <summary>A flip whose prefab templates go under a new inactive object named <paramref name="templatesName" />.</summary>
    public SideFlip(string templatesName)
    {
        var templates = new GameObject(templatesName);
        templates.SetActive(false);
        Templates = templates.transform;
    }

    /// <summary>The inactive object holding the flipped prefab templates; its owner destroys it with the unit.</summary>
    public Transform Templates { get; }

    /// <summary>The object layers swapped.</summary>
    public int Layers { get; private set; }

    /// <summary>The layer masks swapped.</summary>
    public int Masks { get; private set; }

    /// <summary>The names of the prefabs replaced by flipped templates.</summary>
    public List<string> Prefabs { get; } = [];

    /// <summary>Flips every object and game component below <paramref name="root" />.</summary>
    public void Apply(GameObject root)
    {
        foreach (var transform in root.GetComponentsInChildren<Transform>(true))
        {
            var swapped = UnitSides.SwapLayer(transform.gameObject.layer);
            if (swapped == transform.gameObject.layer)
                continue;
            transform.gameObject.layer = swapped;
            Layers++;
        }

        foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
            if (component != null && component.GetType().Assembly == GameAssembly)
                FlipFields(component);
    }

    /// <summary>
    ///     Moves every object below <paramref name="root" /> on an enemy-side layer (units 9, projectiles 10) to the player
    ///     side's (6, 7); returns how many it moved.
    /// </summary>
    public static int JoinPlayerSide(GameObject root)
    {
        var moved = 0;
        foreach (var transform in root.GetComponentsInChildren<Transform>(true))
        {
            var layer = transform.gameObject.layer;
            if (UnitSides.OfLayer(layer) != UnitSide.Enemy && layer != UnitSides.EnemyProjectileLayer)
                continue;
            transform.gameObject.layer = UnitSides.SwapLayer(layer);
            moved++;
        }

        return moved;
    }

    /// <summary>
    ///     Clears the player side's layers (6, 7) from every layer mask of the game's components below
    ///     <paramref name="root" />, so nothing they hit, damage, destroy or detect is on the player's side; returns how many
    ///     masks it changed.
    /// </summary>
    public static int SparePlayerSide(GameObject root)
    {
        const int playerSide = (1 << UnitSides.PlayerLayer) | (1 << UnitSides.PlayerProjectileLayer);
        var spared = 0;
        foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (component == null || component.GetType().Assembly != GameAssembly)
                continue;
            for (var type = component.GetType(); type != null && type.Assembly == GameAssembly; type = type.BaseType)
            foreach (var field in type.GetFields(InstanceFields))
            {
                if (field.FieldType != typeof(LayerMask))
                    continue;
                var mask = ((LayerMask)field.GetValue(component)).value;
                if ((mask & playerSide) == 0)
                    continue;
                field.SetValue(component, (LayerMask)(mask & ~playerSide));
                spared++;
            }
        }

        return spared;
    }

    /// <summary>What the flip changed, for the log.</summary>
    public string Describe() =>
        $"{Layers} object layer(s), {Masks} layer mask(s), {Prefabs.Count} prefab template(s) [{string.Join(", ", Prefabs)}]";

    private void FlipFields(MonoBehaviour component)
    {
        for (var type = component.GetType(); type != null && type.Assembly == GameAssembly; type = type.BaseType)
        foreach (var field in type.GetFields(InstanceFields))
        {
            if (field.FieldType == typeof(LayerMask))
            {
                var mask = (LayerMask)field.GetValue(component);
                var swapped = UnitSides.SwapMask(mask.value);
                if (swapped == mask.value)
                    continue;
                field.SetValue(component, (LayerMask)swapped);
                Masks++;
            }
            else if (field.FieldType == typeof(GameObject))
            {
                if (Flipped(field.GetValue(component) as GameObject) is { } flipped)
                    field.SetValue(component, flipped);
            }
            else if (typeof(Component).IsAssignableFrom(field.FieldType))
            {
                if (field.GetValue(component) is Component reference && reference != null && reference.transform.parent == null
                    && Flipped(reference.gameObject) is { } flipped)
                    field.SetValue(component, flipped.GetComponent(reference.GetType()));
            }
            else if (field.FieldType == typeof(GameObject[]))
            {
                if (field.GetValue(component) is GameObject[] prefabs)
                    for (var i = 0; i < prefabs.Length; i++)
                        if (Flipped(prefabs[i]) is { } flipped)
                            prefabs[i] = flipped;
            }
            else if (field.FieldType == typeof(List<GameObject>))
            {
                if (field.GetValue(component) is List<GameObject> prefabs)
                    for (var i = 0; i < prefabs.Count; i++)
                        if (Flipped(prefabs[i]) is { } flipped)
                            prefabs[i] = flipped;
            }
        }
    }

    // A flipped template of a prefab asset that carries a side; null for scene objects and side-less prefabs.
    private GameObject? Flipped(GameObject? prefab)
    {
        if (prefab == null || prefab.scene.IsValid() || !NeedsFlip(prefab))
            return null;
        if (_flippedPrefabs.TryGetValue(prefab, out var flipped))
            return flipped;

        flipped = Object.Instantiate(prefab, Templates);
        flipped.name = prefab.name;
        _flippedPrefabs[prefab] = flipped;
        Prefabs.Add(prefab.name);
        Apply(flipped);
        return flipped;
    }

    private bool NeedsFlip(GameObject prefab)
    {
        if (_needsFlip.TryGetValue(prefab, out var needs))
            return needs;
        // Marked first, so a prefab that references itself (directly or through another) ends the search.
        _needsFlip[prefab] = false;
        needs = prefab.GetComponentsInChildren<Transform>(true).Any(t => UnitSides.SwapLayer(t.gameObject.layer) != t.gameObject.layer)
                || prefab.GetComponentsInChildren<MonoBehaviour>(true).Any(c => c != null && c.GetType().Assembly == GameAssembly && CarriesSide(c));
        _needsFlip[prefab] = needs;
        return needs;
    }

    private bool CarriesSide(MonoBehaviour component)
    {
        for (var type = component.GetType(); type != null && type.Assembly == GameAssembly; type = type.BaseType)
        foreach (var field in type.GetFields(InstanceFields))
            switch (field.GetValue(component))
            {
                case LayerMask mask when UnitSides.CarriesSide(mask.value):
                case GameObject go when IsSidedPrefab(go):
                case Component reference when reference != null && reference.transform.parent == null && IsSidedPrefab(reference.gameObject):
                case IEnumerable<GameObject> prefabs when prefabs.Any(IsSidedPrefab):
                    return true;
            }

        return false;
    }

    private bool IsSidedPrefab(GameObject? prefab) => prefab != null && !prefab.scene.IsValid() && NeedsFlip(prefab);
}
