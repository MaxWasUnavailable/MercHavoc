using System.Collections.Generic;
using System.Linq;
using DataManager;
using ManagerData;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Units;
using UnityEngine;
using Selection = DataManager.PlayerLoadoutManager.LoadoutSelections.VehicleSelection;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Moves unit loadouts in and out of the game's single active loadout (<see cref="PlayerLoadoutData" />).
///     <see cref="PlayerLoadoutManager" /> keeps one selection per chassis, which it applies whenever a chassis is
///     selected; a unit is swapped in by writing its loadout into its chassis's selection before that. A unit deployed
///     beside the selected one gets a runtime loadout of its own (<see cref="Build" />).
/// </summary>
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager._loadoutSelections))]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager._playerLoadoutData))]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager._itemsData))]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager.HandleVehicleSelection))]
internal static class UnitLoadouts
{
    /// <summary>The unit loadout fitted in <paramref name="data" />.</summary>
    public static UnitLoadout Read(PlayerLoadoutData data)
    {
        var weaponMounts = data.SelectedVehicleItem == null || data.SelectedVehicleItem.WeaponMounts == null ? 0 : data.SelectedVehicleItem.WeaponMounts.Count;
        var weapons = (data.SelectedWeaponItems ?? [])
            .Select((item, mount) => (item, mount))
            .Where(w => w.mount < weaponMounts && w.item != null)
            .Select(w => new WeaponFit(w.mount, w.item.UnlockGuid))
            .ToList();
        var modules = (data.SelectedModulesByGroup ?? [])
            .SelectMany((group, mount) => (group?.Slots ?? [])
                .Select((slot, index) => (slot, index))
                .Where(s => s.slot.Module != null && s.slot.AnchorIndex == s.index)
                .Select(s => new ModuleFit(mount, s.index, s.slot.Module.UnlockGuid)))
            .ToList();
        var supports = (data.SelectedSupportItems ?? [])
            .Select((item, slot) => (item, slot))
            .Where(s => s.item != null)
            .Select(s => new SupportFit(s.slot, s.item.UnlockGuid))
            .ToList();
        var groups = (data.WeaponGroups ?? [])
            .Where(group => group != null)
            .Select(group => new WeaponGroup(group.SalvoFire, (group.Weapons ?? []).ToList()))
            .ToList();
        return new UnitLoadout(weapons, modules, supports, groups);
    }

    /// <summary>Makes <paramref name="loadout" /> on <paramref name="vehicle" /> the active loadout.</summary>
    public static void Apply(PlayerLoadoutManager manager, VehicleItemData vehicle, UnitLoadout loadout)
    {
        Stage(manager, vehicle, loadout);
        manager.HandleVehicleSelection(vehicle);
    }

    /// <summary>
    ///     Writes <paramref name="loadout" /> into the manager's selection for <paramref name="vehicle" /> and sets the
    ///     support items, so selecting the chassis next applies the loadout.
    /// </summary>
    public static void Stage(PlayerLoadoutManager manager, VehicleItemData vehicle, UnitLoadout loadout)
    {
        var items = ItemsByGuid(manager._itemsData);
        var selections = manager._loadoutSelections;
        var selection = selections.VehicleSelections.FirstOrDefault(s => (s.VehicleItem != null && s.VehicleItem.UnlockGuid == vehicle.UnlockGuid) ||
                                                                         s.VehicleGUID == vehicle.UnlockGuid);
        if (selection == null)
        {
            selection = new Selection();
            selections.VehicleSelections.Add(selection);
        }

        selection.VehicleItem = vehicle;
        selection.VehicleGUID = vehicle.UnlockGuid;
        selection.SelectedWeaponItems = new EquipmentItemData[selection.SelectedWeaponItems?.Length ?? 16];
        foreach (var weapon in loadout.Weapons.Where(w => w.Mount < selection.SelectedWeaponItems.Length))
            selection.SelectedWeaponItems[weapon.Mount] = Find<EquipmentItemData>(items, weapon.Item);

        selection.WeaponGroups = loadout.WeaponGroups.Count == 0
            ? null
            : loadout.WeaponGroups.Select(group => new PlayerLoadoutData.WeaponGroup { SalvoFire = group.Salvo, Weapons = group.Mounts.ToList() }).ToList();

        var moduleMounts = vehicle.ModulesMounts == null ? 0 : vehicle.ModulesMounts.Count;
        selection.ModuleGroups = Enumerable.Range(0, moduleMounts)
            .Select(mount => new Selection.ModuleGroup
            {
                Placements = loadout.Modules
                    .Where(module => module.Mount == mount)
                    .Select(module => new Selection.ModulePlacement { Module = Find<ModuleItemData>(items, module.Item), AnchorSlot = module.Slot })
                    .Where(placement => placement.Module != null)
                    .ToList()
            })
            .ToList();

        var data = manager._playerLoadoutData;
        for (var slot = 0; slot < selections.SelectedSupportItems.Length; slot++)
        {
            var support = loadout.Supports.FirstOrDefault(s => s.Slot == slot);
            selections.SelectedSupportItems[slot] = support == null ? null : Find<EquipmentItemData>(items, support.Item);
            if (data != null && slot < data.SelectedSupportItems.Length)
                data.SelectedSupportItems[slot] = selections.SelectedSupportItems[slot];
        }
    }

    /// <summary>
    ///     A new runtime loadout of <paramref name="loadout" /> on <paramref name="vehicle" />, with items looked up in
    ///     <paramref name="items" />; the game's active loadout is untouched. Weapon groups stay the game's default when
    ///     the unit has none.
    /// </summary>
    public static PlayerLoadoutData Build(VehicleItemData vehicle, UnitLoadout loadout, IEnumerable<ItemData> items)
    {
        var byGuid = ItemsByGuid(items);
        var data = ScriptableObject.CreateInstance<PlayerLoadoutData>();
        data.SelectedVehicleItem = vehicle;
        foreach (var weapon in loadout.Weapons.Where(w => w.Mount < data.SelectedWeaponItems.Length))
            data.SelectedWeaponItems[weapon.Mount] = Find<EquipmentItemData>(byGuid, weapon.Item);
        foreach (var support in loadout.Supports.Where(s => s.Slot < data.SelectedSupportItems.Length))
            data.SelectedSupportItems[support.Slot] = Find<EquipmentItemData>(byGuid, support.Item);
        data.ClearAllModules();
        foreach (var module in loadout.Modules)
            data.TrySetModule(module.Mount, module.Slot, Find<ModuleItemData>(byGuid, module.Item), out _);
        if (loadout.WeaponGroups.Count > 0)
            data.WeaponGroups = loadout.WeaponGroups
                .Select(group => new PlayerLoadoutData.WeaponGroup { SalvoFire = group.Salvo, Weapons = group.Mounts.ToList() })
                .ToList();
        data.CalculateWeight();
        return data;
    }

    private static Dictionary<string, ItemData> ItemsByGuid(ItemsData itemsData) => ItemsByGuid(itemsData.Items);

    private static Dictionary<string, ItemData> ItemsByGuid(IEnumerable<ItemData> source)
    {
        var items = new Dictionary<string, ItemData>();
        foreach (var item in source.Where(item => item != null && !string.IsNullOrEmpty(item.UnlockGuid)))
            items.TryAdd(item.UnlockGuid, item);
        return items;
    }

    private static T? Find<T>(Dictionary<string, ItemData> items, string guid) where T : ItemData =>
        items.TryGetValue(guid, out var item) ? item as T : null;
}
