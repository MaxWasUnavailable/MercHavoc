using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     The weapon prefabs of weapon item variants: clones of their base items' prefabs under one hidden, inactive object that
///     outlives scene loads. Nothing of a template awakes while it lies there; its own <c>activeSelf</c> is the prefab's, so
///     a weapon instantiated from it (<c>P_WeaponSpawner.LoadWeapon</c>) is as active as one from the prefab. A component
///     added to a template is on every weapon spawned from it.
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

        var template = Object.Instantiate(prefab, _root.transform);
        template.name = prefab.name;
        return template;
    }
}
