using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MercHavoc.Common.Items;

/// <summary>
///     Runtime copies of game items that mods make, such as a unit's own copy of its chassis's data, which keeps its item's
///     <see cref="UnlockableData.UnlockGuid" />, or an item variant's copy of its base item under a key of its own. Lookups
///     over the loaded items (<see cref="Loaded{T}" />) leave the copies out. The projectiles of a copy's weapon may be
///     runtime templates (<see cref="IsTemplate" />), which stand for prefabs though they lie in a scene.
/// </summary>
public static class ItemCopies
{
    private static readonly HashSet<ItemData> Copies = [];
    private static readonly HashSet<GameObject> Templates = [];

    /// <summary>Registers <paramref name="copy" /> as a runtime copy.</summary>
    public static void Add(ItemData copy) => Copies.Add(copy);

    /// <summary>True if <paramref name="item" /> is a runtime copy rather than a loaded item.</summary>
    public static bool IsCopy(ItemData item) => Copies.Contains(item);

    /// <summary>Registers <paramref name="template" /> as a runtime template.</summary>
    public static void AddTemplate(GameObject template) => Templates.Add(template);

    /// <summary>True if <paramref name="gameObject" /> is the root of a runtime template.</summary>
    public static bool IsTemplate(GameObject gameObject) => Templates.Contains(gameObject);

    /// <summary>The loaded items of type <typeparamref name="T" />, without the runtime copies.</summary>
    public static IEnumerable<T> Loaded<T>() where T : ItemData =>
        Resources.FindObjectsOfTypeAll<T>().Where(item => item != null && !Copies.Contains(item));
}
