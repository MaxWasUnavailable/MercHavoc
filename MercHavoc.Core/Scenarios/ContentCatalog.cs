using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Units;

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
/// <param name="Type">For equipment and modules, the game's name of its item type.</param>
/// <param name="Size">For equipment, the game's name of its size.</param>
/// <param name="SlotCost">For a module, the number of module slots it fills.</param>
/// <param name="Mounts">For a vehicle, what it can fit; null means nothing.</param>
public sealed record ContentItem(string Guid, ContentKind Kind, string Type = "", string Size = "", int SlotCost = 1, ChassisMounts? Mounts = null);

/// <summary>The game items that content files can reference, looked up by identifier.</summary>
public sealed class ContentCatalog
{
    private readonly Dictionary<string, ContentItem> _items = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ModuleMountSpec> _moduleMountTypes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Creates a catalog; the first item with a given identifier wins. <paramref name="mountModifierTypes" /> are the
    ///     game's names of the weapon mount modifier types.
    /// </summary>
    public ContentCatalog(IEnumerable<ContentItem> items, IEnumerable<string>? mountModifierTypes = null)
    {
        foreach (var item in items)
            if (!_items.ContainsKey(item.Guid))
                _items.Add(item.Guid, item);

        var equipment = _items.Values.Where(item => item.Kind == ContentKind.Equipment).ToList();
        EquipmentTypes = new HashSet<string>(equipment.Select(item => item.Type).Where(type => type != ""), StringComparer.OrdinalIgnoreCase);
        EquipmentSizes = new HashSet<string>(equipment.Select(item => item.Size).Where(size => size != ""), StringComparer.OrdinalIgnoreCase);
        foreach (var mount in _items.Values.SelectMany(item => item.Mounts?.Modules ?? []).Where(mount => mount.MountType != ""))
            _moduleMountTypes.TryAdd(mount.MountType, mount);
        MountModifierTypes = new HashSet<string>(mountModifierTypes ?? [], StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Number of items in the catalog.</summary>
    public int Count => _items.Count;

    /// <summary>The item types of the equipment, by the game's type name.</summary>
    public IReadOnlyCollection<string> EquipmentTypes { get; }

    /// <summary>The sizes of the equipment, by the game's size name.</summary>
    public IReadOnlyCollection<string> EquipmentSizes { get; }

    /// <summary>The game's names of the weapon mount modifier types.</summary>
    public IReadOnlyCollection<string> MountModifierTypes { get; }

    /// <summary>
    ///     Looks up the module mount type named <paramref name="mountType" /> among the chassis's module mounts: the module
    ///     types it takes.
    /// </summary>
    public bool TryGetModuleMountType(string mountType, out IReadOnlyList<string> moduleTypes)
    {
        moduleTypes = _moduleMountTypes.TryGetValue(mountType, out var mount) ? mount.Types : [];
        return _moduleMountTypes.ContainsKey(mountType);
    }

    /// <summary>Looks up the item with identifier <paramref name="guid" />.</summary>
    public bool TryGet(string guid, out ContentItem item) => _items.TryGetValue(guid, out item!);
}
