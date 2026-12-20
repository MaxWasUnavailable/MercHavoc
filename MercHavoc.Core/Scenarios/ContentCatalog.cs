using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Items;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Scenarios;

/// <summary>The kinds of game item that content files reference.</summary>
public enum ContentKind
{
    /// <summary>A fieldable chassis.</summary>
    Vehicle,

    /// <summary>A weapon.</summary>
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
/// <param name="Modded">True for an item of a JSON vehicle mod; content may name it only with <c>requires</c> (<see cref="ModRequirement" />).</param>
/// <param name="Base">For an item variant (<see cref="ItemVariant" />), the identifier of its base item; null otherwise.</param>
/// <param name="Uniqueness">For a module, whether it may be fitted more than once.</param>
public sealed record ContentItem(
    string Guid,
    ContentKind Kind,
    string Type = "",
    string Size = "",
    int SlotCost = 1,
    ChassisMounts? Mounts = null,
    bool Modded = false,
    string? Base = null,
    ModuleUniqueness Uniqueness = ModuleUniqueness.None);

/// <summary>The game items that content files can reference, looked up by identifier.</summary>
public sealed class ContentCatalog
{
    private readonly Dictionary<string, ContentItem> _items = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ModuleMountSpec> _moduleMountTypes = new(StringComparer.OrdinalIgnoreCase);
    private readonly IReadOnlyList<string> _mountModifierTypes;
    private ContentCatalog? _unmarked;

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
        _mountModifierTypes = (mountModifierTypes ?? []).ToList();
        MountModifierTypes = new HashSet<string>(_mountModifierTypes, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Number of items in the catalog.</summary>
    public int Count => _items.Count;

    /// <summary>Every item in the catalog.</summary>
    public IEnumerable<ContentItem> Items => _items.Values;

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

    /// <summary>
    ///     The requirements among <paramref name="requires" /> that aren't met: a modded item that isn't in the catalog,
    ///     because the mod isn't installed.
    /// </summary>
    public IReadOnlyList<string> Missing(IEnumerable<string> requires) =>
        requires.Where(item => !_items.TryGetValue(item, out var found) || !found.Modded).ToList();

    /// <summary>
    ///     The catalog as an entry that requires <paramref name="requires" /> sees it: modded items it doesn't require are
    ///     left out, so naming one without <c>requires</c> is an unknown item like a typo.
    /// </summary>
    public ContentCatalog Allowing(IReadOnlyCollection<string> requires)
    {
        if (!_items.Values.Any(item => item.Modded))
            return this;
        return requires.Count == 0 ? _unmarked ??= Without(requires) : Without(requires);
    }

    /// <summary>
    ///     The catalog with <paramref name="itemVariants" />, checked against it, added under their keys, each as what its
    ///     base item is, so it fits where that fits, with a module's own uniqueness.
    /// </summary>
    public ContentCatalog With(IEnumerable<ItemVariant> itemVariants) =>
        new(_items.Values.Concat(itemVariants.Select(itemVariant => itemVariant.AsContent(_items[itemVariant.Item]))), _mountModifierTypes);

    private ContentCatalog Without(IReadOnlyCollection<string> requires) =>
        new(_items.Values.Where(item => !ModRequirement.IsExcluded(item.Modded, item.Guid, requires)), _mountModifierTypes);

    /// <summary>Looks up the item with identifier <paramref name="guid" />.</summary>
    public bool TryGet(string guid, out ContentItem item) => _items.TryGetValue(guid, out item!);
}
