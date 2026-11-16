using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>The loaded game items by <see cref="UnlockableData.UnlockGuid" />, for tiles and item properties.</summary>
internal sealed class ItemLookup
{
    private readonly Dictionary<string, ItemData> _items = new(StringComparer.OrdinalIgnoreCase);

    public ItemLookup()
    {
        foreach (var item in Resources.FindObjectsOfTypeAll<ItemData>().Where(i => i != null && !string.IsNullOrEmpty(i.UnlockGuid)))
            _items.TryAdd(item.UnlockGuid, item);
    }

    /// <summary>The item <paramref name="id" />, or null when none is loaded.</summary>
    public ItemData? Find(string id) => _items.TryGetValue(id, out var item) ? item : null;

    /// <summary>The item's display name, or <paramref name="id" /> itself for an unknown item.</summary>
    public string Name(string id) => Find(id) is { } item ? item.ItemName : id;
}
