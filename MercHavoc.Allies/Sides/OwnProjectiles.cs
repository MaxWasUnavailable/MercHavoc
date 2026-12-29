using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Items;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Allies.Sides;

/// <summary>
///     Projectiles of a player-side vehicle's own, whose damage can be changed: each shared prefab its weapons and
///     projectiles refer to that deals damage (<see cref="DamageDealer" />), or leads to one that does, is replaced by a
///     clone kept under <see cref="Templates" />, an inactive object.
/// </summary>
internal sealed class OwnProjectiles
{
    private readonly Dictionary<GameObject, GameObject?> _clones = new();

    /// <summary>Projectiles whose clones go under a new inactive object named <paramref name="templatesName" />.</summary>
    public OwnProjectiles(string templatesName)
    {
        var templates = new GameObject(templatesName);
        templates.SetActive(false);
        Templates = templates.transform;
    }

    /// <summary>The inactive object holding the clones; its owner destroys it with the vehicle.</summary>
    public Transform Templates { get; }

    /// <summary>Puts the clones in place of the shared prefabs on everything below <paramref name="root" />.</summary>
    public void Attach(GameObject root) => PrefabReferences.Replace(root, Own);

    private GameObject? Own(GameObject prefab)
    {
        if (_clones.TryGetValue(prefab, out var known))
            return known;
        if (!PrefabReferences.Reachable(prefab).Any(reached => DamageDealer.Below(reached).Count > 0))
            return _clones[prefab] = null;

        var clone = Object.Instantiate(prefab, Templates);
        clone.name = prefab.name;
        _clones[prefab] = clone;
        Attach(clone);
        return clone;
    }
}
