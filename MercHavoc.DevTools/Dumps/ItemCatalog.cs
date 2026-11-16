using System;
using System.Collections.Generic;
using System.Linq;
using ManagerData;
using MercHavoc.Common.Items;
using UnityEngine;

namespace MercHavoc.DevTools.Dumps;

/// <summary>
///     The <see cref="ItemData" /> assets currently loaded, with whether the game's item list contains them and the
///     research notes that unlock them.
/// </summary>
internal sealed class ItemCatalog
{
    private readonly HashSet<ItemData> _listed;
    private readonly ILookup<ItemData, ResearchNoteData> _researchByItem;

    public ItemCatalog()
    {
        Items = ItemCopies.Loaded<ItemData>()
            .OrderBy(i => i.Category)
            .ThenBy(i => i.ItemName, StringComparer.Ordinal)
            .ThenBy(i => i.name, StringComparer.Ordinal)
            .ThenBy(i => i.UnlockGuid, StringComparer.Ordinal)
            .ToList();
        _listed = new HashSet<ItemData>(Resources.FindObjectsOfTypeAll<ItemsData>()
            .Where(d => d.Items != null)
            .SelectMany(d => d.Items)
            .Where(i => i != null));
        var notes = Resources.FindObjectsOfTypeAll<ResearchNoteData>();
        HasResearch = notes.Length > 0;
        _researchByItem = notes
            .Where(n => n.Unlocks != null)
            .SelectMany(n => n.Unlocks.Where(i => i != null).Select(i => (item: i, note: n)))
            .ToLookup(p => p.item, p => p.note);
    }

    /// <summary>Loaded items ordered by category, name, asset name and GUID.</summary>
    public IReadOnlyList<ItemData> Items { get; }

    /// <summary>Whether research notes are loaded; they are not on the opening screen, so research costs are missing there.</summary>
    private bool HasResearch { get; }

    /// <summary>Suffix for a dump result line that warns when research costs are missing.</summary>
    public string ResearchNote => HasResearch ? "" : " (no research notes loaded, so no research costs; dump from the main menu for those)";

    public object Describe(ItemData item) => new
    {
        guid = item.UnlockGuid,
        itemName = item.ItemName,
        asset = item.name,
        category = item.Category,
        type = item.ItemType == null ? null : item.ItemType.TypeName,
        listed = _listed.Contains(item),
        isModded = item.IsModded,
        prefab = DumpFile.NameOf(item.ItemPrefab),
        shortDescription = item.ShortDescription,
        properties = item.Properties?.Select(p => new
        {
            kind = p.PropertyTypeData == null ? null : p.PropertyTypeData.TypeName,
            name = p.Name,
            value = p.Value
        }).ToArray(),
        research = _researchByItem[item]
            .OrderBy(n => n.name, StringComparer.Ordinal)
            .Select(n => new
            {
                note = n.name,
                cost = n.ResourceCost?.Select(c => new { resource = c.ResourceData == null ? null : c.ResourceData.Name, amount = c.Amount }).ToArray()
            }).ToArray(),
        vehicle = item is VehicleItemData v ? DescribeVehicle(v) : null,
        equipment = item is EquipmentItemData e
            ? new { size = e.Size, maxAmmo = e.MaxAmmo, reloadTime = e.ReloadTime, weight = e.Weight }
            : null,
        module = item is ModuleItemData m ? DescribeModule(m) : null
    };

    private static object DescribeVehicle(VehicleItemData v) => new
    {
        maxHealth = v.MaxHealth,
        maxArmor = v.MaxArmor,
        maxShield = v.MaxShield,
        healthRegeneration = v.HealthRegeneration,
        armorRegeneration = v.ArmorRegeneration,
        shieldRegeneration = v.ShieldRegeneration,
        modifiers = v.VehicleModifiers?.Select(x => new { type = x.ModifierType, amount = x.ModifierAmount }).ToArray(),
        weaponMounts = DescribeMounts(v.WeaponMounts),
        moduleMounts = v.ModulesMounts?.Select((x, i) => new
        {
            index = i,
            mountType = x.ModuleMountType == null ? null : x.ModuleMountType.TypeName,
            slots = x.ModuleSlots,
            allowedModuleTypes = x.ModuleMountType == null ? null : TypeNames(x.ModuleMountType.AllowedModuleTypes)
        }).ToArray(),
        equipmentMounts = DescribeMounts(v.EquipmentMounts)
    };

    private static object[]? DescribeMounts(List<EquipmentMount>? mounts) => mounts?.Select((x, i) => (object)new
    {
        index = i,
        allowedSizes = x.AllowedSizes?.ToArray(),
        allowedTypes = TypeNames(x.AllowedTypes),
        modifiers = x.Modifiers?.Select(y => new { type = y.ModifierType, amount = y.ModifierAmount }).ToArray()
    }).ToArray();

    private static object DescribeModule(ModuleItemData m) => new
    {
        slotCost = m.SlotCost,
        weight = m.Weight,
        uniqueness = m.Uniqueness,
        moduleModifiers = m.ModuleModifiers?.Select(x => new { type = x.ModifierType, amount = x.ModifierAmount }).ToArray(),
        vehicleModifiers = m.VehicleModifiers?.Select(x => new { type = x.ModifierType, amount = x.ModifierAmount }).ToArray(),
        weaponMountModifiers = m.WeaponMountModifiers?.Select(x => new { type = x.ModifierType, amount = x.ModifierAmount }).ToArray()
    };

    private static string?[]? TypeNames(List<ItemTypeData>? types) =>
        types?.Select(t => t == null ? null : t.TypeName).ToArray();
}
