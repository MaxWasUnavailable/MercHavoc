using System.Collections.Generic;
using System.Linq;
using ManagerData;
using MercHavoc.Common.Requirements;
using UI.VehicleBuilder;
using UnityEngine;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Removed weapon mounts (<see cref="RemovedMounts" />) in the vehicle builder: their slot cards are hidden and can't be
///     picked, so no item list opens for them; the weapon groups panel has no column for them; and the builder's
///     empty weapon slot warning counts only the mounts that remain. A hidden card stays active, since the builder
///     re-activates its slot cards every frame, and is hidden through a canvas group of its own instead.
/// </summary>
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(EquipmentSlotCardHandler), nameof(EquipmentSlotCardHandler._mountType))]
[RequiresMember(typeof(EquipmentSlotCardHandler), nameof(EquipmentSlotCardHandler._mount))]
[RequiresMember(typeof(WeaponGroupPanel), nameof(WeaponGroupPanel._playerLoadoutData))]
[RequiresMember(typeof(WeaponGroupPanel), nameof(WeaponGroupPanel._weaponColumn))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._invalidError))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._noWeaponError))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._emptyWeaponError))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._emptySupportError))]
internal static class BuilderMounts
{
    private static readonly HashSet<CanvasGroup> Hiding = [];

    /// <summary>True if <paramref name="card" /> stands for a removed weapon mount.</summary>
    public static bool Removes(EquipmentSlotCardHandler card) =>
        card._mountType == LoadoutItemSelectionManager.MountType.Weapon && RemovedMounts.IsRemoved(card._mount);

    /// <summary>Hides <paramref name="card" /> while it stands for a removed weapon mount, and shows it again once it doesn't.</summary>
    public static void Show(EquipmentSlotCardHandler card)
    {
        var group = card.GetComponent<CanvasGroup>();
        var ours = group != null && Hiding.Contains(group);
        if (!Removes(card))
        {
            if (ours)
                Set(group!, true);
            return;
        }

        if (group == null)
        {
            Hiding.RemoveWhere(hiding => hiding == null);
            group = card.gameObject.AddComponent<CanvasGroup>();
            Hiding.Add(group);
        }
        else if (!ours)
            return;
        Set(group, false);
    }

    /// <summary>Hides the columns of <paramref name="panel" /> that stand for removed weapon mounts.</summary>
    public static void HideColumns(WeaponGroupPanel panel)
    {
        var vehicle = panel._playerLoadoutData == null ? null : panel._playerLoadoutData.SelectedVehicleItem;
        foreach (var column in panel._weaponColumn ?? [])
            if (column != null && RemovedMounts.IsRemoved(vehicle, column.WeaponId))
                column.gameObject.SetActive(false);
    }

    /// <summary>
    ///     The builder's loadout validity for <paramref name="data" /> with the empty weapon slot warning counting only the
    ///     weapon mounts that remain; <paramref name="valid" /> as the game found it when the vehicle has none removed.
    /// </summary>
    public static bool Validity(LoadoutItemSelectionManager manager, PlayerLoadoutData? data, bool valid)
    {
        var vehicle = data == null ? null : data.SelectedVehicleItem;
        if (vehicle == null || RemovedMounts.Remaining(vehicle) == (vehicle.WeaponMounts?.Count(mount => mount != null) ?? 0))
            return valid;

        var empty = (data!.SelectedWeaponItems ?? []).Count(item => item != null) < RemovedMounts.Remaining(vehicle);
        if (manager._emptyWeaponError != null)
            manager._emptyWeaponError.SetActive(empty);
        valid = !empty && !Shown(manager._noWeaponError) && !Shown(manager._emptySupportError);
        if (manager._invalidError != null)
            manager._invalidError.SetActive(!valid);
        return valid;
    }

    private static bool Shown(GameObject? error) => error != null && error.activeSelf;

    private static void Set(CanvasGroup group, bool shown)
    {
        group.alpha = shown ? 1f : 0f;
        group.interactable = shown;
        group.blocksRaycasts = shown;
    }
}
