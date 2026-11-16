using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;
using UI.VehicleBuilder;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Turns picking a chassis in the vehicle builder into selecting the outfit's unit of that chassis, on the unit's
///     own vehicle data, and keeps module and support picks from taking the selected unit's locked items off.
/// </summary>
[HarmonyPatch(typeof(LoadoutItemSelectionManager))]
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._loadoutData))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._selectedModuleGroupId))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._selectedModuleSlotId))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._selectedMountType))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._selectedSlotId))]
internal static class LoadoutItemSelectionManagerPatch
{
    // Skips the switch to a chassis the outfit has no unit of: the game would carry the current weapons over to it.
    // Otherwise switches to the unit's vehicle data, which differs from the chassis's when its mounts do.
    [HarmonyPatch(nameof(LoadoutItemSelectionManager.HandleVehicleSelection))]
    [HarmonyPrefix]
    private static bool HandleVehicleSelectionPrefix(ref VehicleItemData vehicleItem)
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return true;

        try
        {
            var vehicle = UnitBay.SwitchToChassis(vehicleItem);
            if (vehicle == null)
                return false;
            vehicleItem = vehicle;
            return true;
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to switch the outfit's selected unit; the vehicle builder switches chassis as in vanilla", e);
            return true;
        }
    }

    [HarmonyPatch(nameof(LoadoutItemSelectionManager.HandleVehicleSelection))]
    [HarmonyPostfix]
    private static void HandleVehicleSelectionPostfix()
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return;

        try
        {
            BuilderLocks.ShowSupportSlots();
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to show the locked support slots in the vehicle builder", e);
        }
    }

    // Skips placing or clearing a module that would take a locked module off its slots.
    [HarmonyPatch(nameof(LoadoutItemSelectionManager.HandleModuleItemSelected))]
    [HarmonyPrefix]
    private static bool HandleModuleItemSelectedPrefix(LoadoutItemSelectionManager __instance, ModuleItemData moduleData)
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null || __instance._loadoutData == null)
            return true;

        try
        {
            return !BuilderLocks.BlocksPlacement(__instance._loadoutData, __instance._selectedModuleGroupId, __instance._selectedModuleSlotId, moduleData);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to check a module placement against the locked modules; it is placed", e);
            return true;
        }
    }

    // Skips a support pick that would swap a locked support item into the picked slot.
    [HarmonyPatch(nameof(LoadoutItemSelectionManager.HandleEquipmentSelection))]
    [HarmonyPrefix]
    private static bool HandleEquipmentSelectionPrefix(LoadoutItemSelectionManager __instance, EquipmentItemData equipmentData)
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null || __instance._loadoutData == null ||
            __instance._selectedMountType != LoadoutItemSelectionManager.MountType.Support)
            return true;

        try
        {
            return !BuilderLocks.BlocksSupportPick(__instance._loadoutData, __instance._selectedSlotId, equipmentData);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to check a support pick against the locked support items; it is made", e);
            return true;
        }
    }
}
