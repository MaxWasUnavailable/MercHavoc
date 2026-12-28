using System;
using System.Collections.Generic;
using System.Linq;
using AI.Units;
using MercHavoc.Common.Items;
using MercHavoc.Common.Requirements;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Allies.Sides;

/// <summary>
///     Scales the damage a spawned game unit's weapons deal (<see cref="UnitWeaponHandler" />, <see cref="DamageScale" />):
///     each weapon fires scaled clones of its projectiles, with what they set off, and its beam is scaled in place. The
///     clones are shared by every unit with the same factor and kept for the session under an inactive object; the game's
///     prefabs stay as they are.
/// </summary>
[Feature(DamageScale.FeatureName)]
public static class UnitDamage
{
    private static readonly Dictionary<(GameObject Prefab, double Factor), GameObject?> Clones = new();
    private static Transform? _templates;

    /// <summary>
    ///     Multiplies the damage of each weapon below <paramref name="root" />, a unit in the scene, by the
    ///     <paramref name="factor" /> of its object's name.
    /// </summary>
    public static void Scale(GameObject root, Func<string, double> factor)
    {
        if (!DamageScale.IsAvailable)
            return;
        foreach (var weapon in root.GetComponentsInChildren<UnitWeaponHandler>(true))
        {
            var own = factor(weapon.name);
            if (own == 1)
                continue;
            PrefabReferences.Replace(weapon.gameObject, prefab => Clone(prefab, own));
            DamageScale.Apply([weapon.gameObject], own);
        }
    }

    // The scaled clone of a prefab that deals damage or sets off one that does; null for any other.
    private static GameObject? Clone(GameObject prefab, double factor)
    {
        if (Clones.TryGetValue((prefab, factor), out var known))
            return known;
        if (!PrefabReferences.Reachable(prefab).Any(reached => DamageDealer.Below(reached).Count > 0))
            return Clones[(prefab, factor)] = null;

        if (_templates == null)
        {
            var holder = new GameObject("MercHavoc unit damage templates") { hideFlags = HideFlags.HideAndDontSave };
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            _templates = holder.transform;
        }

        var clone = Object.Instantiate(prefab, _templates);
        clone.name = prefab.name;
        Clones[(prefab, factor)] = clone;
        DamageScale.Apply([clone], factor);
        PrefabReferences.Replace(clone, reference => reference == prefab ? clone : Clone(reference, factor));
        return clone;
    }
}
