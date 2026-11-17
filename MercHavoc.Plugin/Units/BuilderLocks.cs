using System;
using System.Collections.Generic;
using System.Linq;
using ManagerData;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.GameMode;
using UI.VehicleBuilder;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The selected unit's locked items in the vehicle builder: their weapon mounts and module slots can't
///     be picked, so no item list or clear row opens for them, and their slot cards are shown as locked. A module placed
///     on another slot may not cover a locked one. The refit's own check (<see cref="RefitRefusal.LockedItems" />) backs
///     this up for anything that moves a locked item another way.
/// </summary>
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(EquipmentSlotCardHandler), nameof(EquipmentSlotCardHandler._mountType))]
[RequiresMember(typeof(EquipmentSlotCardHandler), nameof(EquipmentSlotCardHandler._mountId))]
[RequiresMember(typeof(ModuleSlotCardHandler), nameof(ModuleSlotCardHandler._loadoutData))]
[RequiresMember(typeof(ModuleSlotCardHandler), nameof(ModuleSlotCardHandler._groupId))]
[RequiresMember(typeof(ModuleSlotCardHandler), nameof(ModuleSlotCardHandler._slotId))]
internal static class BuilderLocks
{
    private static readonly Dictionary<Transform, LockedCard> Shown = new();
    private static readonly List<Transform> Destroyed = [];

    /// <summary>True if the selected unit has a weapon locked on the mount <paramref name="card" /> stands for.</summary>
    public static bool Locks(EquipmentSlotCardHandler card) =>
        card._mountType == LoadoutItemSelectionManager.MountType.Weapon && Changes() is { } changes && changes.LocksWeaponMount(card._mountId);

    /// <summary>True if a locked module of the selected unit covers the module slot <paramref name="card" /> stands for.</summary>
    public static bool Locks(ModuleSlotCardHandler card) => card._loadoutData != null && LocksModuleSlot(card._loadoutData, card._groupId, card._slotId);

    /// <summary>
    ///     True if putting <paramref name="module" /> (or clearing, for null) at <paramref name="anchor" /> of the module
    ///     mount <paramref name="group" /> would take a locked module off.
    /// </summary>
    public static bool BlocksPlacement(PlayerLoadoutData data, int group, int anchor, ModuleItemData? module)
    {
        var cost = module == null ? 1 : Math.Max(1, module.SlotCost);
        return Enumerable.Range(anchor, cost).Any(slot => LocksModuleSlot(data, group, slot));
    }

    /// <summary>Shows the weapon mount <paramref name="card" /> as locked or not, by the selected unit's locked items.</summary>
    public static void Show(EquipmentSlotCardHandler card) => Show(card.transform, Locks(card));

    /// <summary>Shows the module slot <paramref name="card" /> as locked or not, by the selected unit's locked items.</summary>
    public static void Show(ModuleSlotCardHandler card) => Show(card.transform, Locks(card));

    // The selected unit's chassis changes while the active loadout is on its chassis; null otherwise or without locks.
    private static ChassisChanges? Changes()
    {
        if (!MercMode.State.IsActive)
            return null;
        var unit = ActiveOutfit.Company?.SelectedUnit;
        var vehicle = UnitBay.ActiveChassis();
        return unit != null && vehicle != null && vehicle.UnlockGuid == unit.Chassis && unit.Changes.Locked.Items.Any() ? unit.Changes : null;
    }

    private static bool LocksModuleSlot(PlayerLoadoutData data, int group, int slot)
    {
        if (Changes() is not { } changes || data.SelectedModulesByGroup == null || group < 0 || group >= data.SelectedModulesByGroup.Count)
            return false;
        var slots = data.SelectedModulesByGroup[group].Slots;
        if (slots == null || slot < 0 || slot >= slots.Length || slots[slot].Module == null)
            return false;
        var anchor = slots[slot].AnchorIndex >= 0 ? slots[slot].AnchorIndex : slot;
        return changes.Locked.Modules.Contains(new ModuleFit(group, anchor, slots[slot].Module.UnlockGuid));
    }

    // A card shown as locked stays so while it is locked and shows the same item card; otherwise it is put back, and
    // shown as locked afresh if it still is. A card that isn't locked and wasn't costs a lookup.
    private static void Show(Transform card, bool locked)
    {
        if (Shown.TryGetValue(card, out var shown))
        {
            if (locked && shown.IsCurrent)
            {
                shown.Hold();
                return;
            }

            shown.Release();
            Shown.Remove(card);
        }

        if (!locked)
            return;
        PruneDestroyed();
        Shown[card] = LockedCard.Lock(card);
    }

    private static void PruneDestroyed()
    {
        Destroyed.Clear();
        foreach (var card in Shown.Keys)
            if (card == null)
                Destroyed.Add(card!);
        foreach (var card in Destroyed)
            Shown.Remove(card);
    }
}
