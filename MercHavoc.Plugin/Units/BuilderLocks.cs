using System;
using System.Linq;
using ManagerData;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UI.VehicleBuilder;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The selected unit's locked items in the vehicle builder: their weapon mounts, support slots and module slots can't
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
    private const string LabelName = "MercHavoc.Locked";

    /// <summary>True if the selected unit has a weapon or support item locked on the slot <paramref name="card" /> stands for.</summary>
    public static bool Locks(EquipmentSlotCardHandler card) => Changes() is { } changes && card._mountType switch
    {
        LoadoutItemSelectionManager.MountType.Weapon => changes.LocksWeaponMount(card._mountId),
        LoadoutItemSelectionManager.MountType.Support => changes.LocksSupportSlot(card._mountId),
        _ => false
    };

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

    /// <summary>
    ///     True if picking <paramref name="item" /> for the support slot <paramref name="slot" /> would take a locked
    ///     support item off its slot: the game swaps a picked item out of the other slot holding it.
    /// </summary>
    public static bool BlocksSupportPick(PlayerLoadoutData data, int slot, EquipmentItemData? item)
    {
        if (Changes() is not { } changes || item == null || data.SelectedSupportItems == null)
            return false;
        return Enumerable.Range(0, data.SelectedSupportItems.Length)
            .Any(other => other != slot && data.SelectedSupportItems[other] == item && changes.LocksSupportSlot(other));
    }

    /// <summary>Shows the weapon or support slot <paramref name="card" /> as locked or not, by the selected unit's locked items.</summary>
    public static void Show(EquipmentSlotCardHandler card) => Show(card.transform, Locks(card));

    /// <summary>Shows the module slot <paramref name="card" /> as locked or not, by the selected unit's locked items.</summary>
    public static void Show(ModuleSlotCardHandler card) => Show(card.transform, Locks(card));

    /// <summary>
    ///     Shows the builder's support slot cards as locked or not. Unlike the weapon and module slot cards, they aren't
    ///     rebuilt when another unit is shown.
    /// </summary>
    public static void ShowSupportSlots()
    {
        foreach (var card in Object.FindObjectsByType<EquipmentSlotCardHandler>(FindObjectsSortMode.None))
            if (card._mountType == LoadoutItemSelectionManager.MountType.Support)
                Show(card);
    }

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

    // A card shown as locked has its buttons (the card layout shown and the hidden ones) disabled and a label; one that
    // was and no longer is gets its buttons back.
    private static void Show(Transform card, bool locked)
    {
        var label = card.Find(LabelName);
        var wasLocked = label != null && label.gameObject.activeSelf;
        if (locked || wasLocked)
            foreach (var button in card.GetComponentsInChildren<Button>(true))
                button.interactable = !locked;

        if (label != null)
            label.gameObject.SetActive(locked);
        else if (locked)
            CreateLabel(card);
    }

    private static void CreateLabel(Transform card)
    {
        var template = card.GetComponentInChildren<TextMeshProUGUI>(true);
        var host = new GameObject(LabelName, typeof(RectTransform));
        host.transform.SetParent(card, false);
        host.AddComponent<LayoutElement>().ignoreLayout = true;
        var rect = (RectTransform)host.transform;
        rect.anchorMin = new Vector2(1, 1);
        rect.anchorMax = new Vector2(1, 1);
        rect.pivot = new Vector2(1, 1);
        rect.anchoredPosition = new Vector2(-4, -2);
        rect.sizeDelta = new Vector2(80, 16);

        var label = host.AddComponent<TextMeshProUGUI>();
        if (template != null)
        {
            label.font = template.font;
            label.fontSize = Math.Min(template.fontSize, 12);
            label.color = template.color;
        }

        label.text = "LOCKED";
        label.alignment = TextAlignmentOptions.TopRight;
        label.raycastTarget = false;
    }
}
