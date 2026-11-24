using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Items;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     The weapon prefabs of weapon item variants: clones of their base items' prefabs under one hidden, inactive object that
///     outlives scene loads. Nothing of a template awakes while it lies there; its own <c>activeSelf</c> is the prefab's, so
///     a weapon instantiated from it (<c>P_WeaponSpawner.LoadWeapon</c>) is as active as one from the prefab. A component
///     added to a template is on every weapon spawned from it. A template lies in a holder of its own, next to the
///     projectile templates that are its own (<see cref="OwnProjectiles" />).
/// </summary>
internal static class WeaponTemplates
{
    private static GameObject? _root;

    /// <summary>A new template of <paramref name="prefab" />.</summary>
    public static GameObject Create(GameObject prefab)
    {
        if (_root == null)
        {
            _root = new GameObject("MercHavoc weapon templates") { hideFlags = HideFlags.HideAndDontSave };
            _root.SetActive(false);
            Object.DontDestroyOnLoad(_root);
        }

        var holder = new GameObject(prefab.name);
        holder.transform.SetParent(_root.transform, false);
        return Clone(prefab, holder.transform);
    }

    /// <summary>Destroys <paramref name="template" /> and its projectile templates.</summary>
    public static void Destroy(GameObject template) => Object.Destroy(template.transform.parent.gameObject);

    /// <summary>
    ///     Gives <paramref name="template" /> projectile templates of its own: every prefab that it references, directly or
    ///     through another, and that deals damage or spawns one that does, is replaced by a clone, registered as a template
    ///     (<see cref="ItemCopies.AddTemplate" />). Returns the clones; the game's prefabs stay as they are.
    /// </summary>
    public static IReadOnlyCollection<GameObject> OwnProjectiles(GameObject template)
    {
        var clones = new Dictionary<GameObject, GameObject>();
        PrefabReferences.Replace(template, Own);
        foreach (var clone in clones.Values)
            ItemCopies.AddTemplate(clone);
        return clones.Values;

        GameObject? Own(GameObject prefab)
        {
            if (clones.TryGetValue(prefab, out var clone))
                return clone;
            if (!PrefabReferences.Reachable(prefab).SelectMany(DamageDealer.Below).Any(dealer => dealer.Damage > 0))
                return null;
            clone = clones[prefab] = Clone(prefab, template.transform.parent);
            PrefabReferences.Replace(clone, Own);
            return clone;
        }
    }

    private static GameObject Clone(GameObject prefab, Transform holder)
    {
        var clone = Object.Instantiate(prefab, holder);
        clone.name = prefab.name;
        return clone;
    }
}
