using System;
using System.Collections.Generic;

namespace MercHavoc.Core.Scenarios;

/// <summary>The kinds of game item that content files reference.</summary>
public enum ContentKind
{
    /// <summary>A fieldable chassis.</summary>
    Vehicle,

    /// <summary>A weapon or support item.</summary>
    Equipment,

    /// <summary>A module that fills module slots.</summary>
    Module
}

/// <summary>A game item by its stable identifier, with the facts content validation needs.</summary>
/// <param name="Guid">The game's identifier for the item.</param>
/// <param name="Kind">What the item is.</param>
/// <param name="WeaponMounts">For a vehicle, its number of weapon mounts.</param>
/// <param name="ModuleMounts">For a vehicle, its number of module mounts.</param>
public sealed record ContentItem(string Guid, ContentKind Kind, int WeaponMounts = 0, int ModuleMounts = 0);

/// <summary>The game items that content files can reference, looked up by identifier.</summary>
public sealed class ContentCatalog
{
    private readonly Dictionary<string, ContentItem> _items = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a catalog; the first item with a given identifier wins.</summary>
    public ContentCatalog(IEnumerable<ContentItem> items)
    {
        foreach (var item in items)
            if (!_items.ContainsKey(item.Guid))
                _items.Add(item.Guid, item);
    }

    /// <summary>Number of items in the catalog.</summary>
    public int Count => _items.Count;

    /// <summary>Looks up the item with identifier <paramref name="guid" />.</summary>
    public bool TryGet(string guid, out ContentItem item) => _items.TryGetValue(guid, out item!);
}
