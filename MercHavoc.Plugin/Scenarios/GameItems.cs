using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     The game's loaded items by <see cref="UnlockableData.UnlockGuid" />, as loaded when the lookup was made. The items
///     are loaded from the title screen on.
/// </summary>
internal sealed class GameItems
{
    private readonly Dictionary<string, ItemData> _items = new(StringComparer.OrdinalIgnoreCase);

    private GameItems()
    {
        foreach (var item in Resources.FindObjectsOfTypeAll<ItemData>().Where(i => i != null && !string.IsNullOrEmpty(i.UnlockGuid)))
            _items.TryAdd(item.UnlockGuid, item);
    }

    /// <summary>Every item, one per identifier.</summary>
    public IEnumerable<ItemData> All => _items.Values.Where(item => item != null);

    /// <summary>Looks up every loaded item.</summary>
    public static GameItems Load() => new();

    /// <summary>The item <paramref name="guid" />, or null when it isn't loaded.</summary>
    public ItemData? Find(string guid) => _items.TryGetValue(guid, out var item) && item != null ? item : null;

    /// <summary>The item's display name, or the identifier itself for an item that isn't loaded.</summary>
    public string Name(string guid)
    {
        var item = Find(guid);
        return item != null ? item.ItemName : guid;
    }
}
