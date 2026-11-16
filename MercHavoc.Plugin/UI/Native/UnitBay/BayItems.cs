using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.UnitBay;

/// <summary>The game's loaded items by identifier, for the unit bay's tiles, names and stats.</summary>
internal sealed class BayItems
{
    private readonly Dictionary<string, ItemData> _items;

    private BayItems(Dictionary<string, ItemData> items) => _items = items;

    /// <summary>Every loaded <see cref="ItemData" /> with an identifier.</summary>
    public static BayItems Load()
    {
        var items = new Dictionary<string, ItemData>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Resources.FindObjectsOfTypeAll<ItemData>().Where(i => i != null && !string.IsNullOrEmpty(i.UnlockGuid)))
            items.TryAdd(item.UnlockGuid, item);
        return new BayItems(items);
    }

    /// <summary>The item <paramref name="guid" />, or null when it isn't loaded.</summary>
    public ItemData? Find(string guid) => _items.TryGetValue(guid, out var item) && item != null ? item : null;

    /// <summary>The item's display name, or the identifier itself for an item that isn't loaded.</summary>
    public string Name(string guid)
    {
        var item = Find(guid);
        return item != null ? item.ItemName : guid;
    }

    /// <summary>True for a module; everything else in stock (weapons, support items) is listed under weapons.</summary>
    public bool IsModule(string guid) => Find(guid) is ModuleItemData;
}
