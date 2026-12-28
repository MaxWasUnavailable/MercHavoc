using System;
using HarmonyLib;
using ManagerData;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;
using UI.VehicleBuilder;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Turns picking a chassis in the vehicle builder into selecting the outfit's unit of that chassis, on the unit's
///     own vehicle data, keeps module picks from taking the active unit's locked items off, and leaves removed weapon
///     mounts out of the empty weapon slot warning.
/// </summary>
[HarmonyPatch(typeof(LoadoutItemSelectionManager))]
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._loadoutData))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._selectedModuleGroupId))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager._selectedModuleSlotId))]
internal static class LoadoutItemSelectionManagerPatch
{
    // Skips the switch to a chassis the outfit has no unit of: the game would carry the current weapons over to it. Skips
    // it while the active unit has a pending refit too, asking the player to confirm or discard that first. Otherwise
    // switches to the unit's vehicle data, which differs from the chassis's when its mounts do.
    [HarmonyPatch(nameof(LoadoutItemSelectionManager.HandleVehicleSelection))]
    [HarmonyPrefix]
    private static bool HandleVehicleSelectionPrefix(ref VehicleItemData vehicleItem)
    {
        try
        {
            var vehicle = UnitBay.SwitchToChassis(vehicleItem, () => BuilderPanel.AskRefit(false));
            if (vehicle == null)
                return false;
            vehicleItem = vehicle;
            return true;
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to switch the outfit's active unit; the vehicle builder switches chassis as in vanilla", e);
            return true;
        }
    }

    [HarmonyPatch(nameof(LoadoutItemSelectionManager.HandleVehicleSelection))]
    [HarmonyPostfix]
    private static void HandleVehicleSelectionPostfix()
    {
        try
        {
            BuilderSupports.Hide();
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to hide the support slots of the vehicle builder", e);
        }
    }

    [HarmonyPatch(nameof(LoadoutItemSelectionManager.CheckLoadoutValidity))]
    [HarmonyPostfix]
    private static void CheckLoadoutValidityPostfix(LoadoutItemSelectionManager __instance, PlayerLoadoutData loadoutData, ref bool __result)
    {
        try
        {
            __result = BuilderMounts.Validity(__instance, loadoutData, __result);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to leave removed weapon mounts out of the vehicle builder's loadout warnings", e);
        }
    }

    // Skips placing or clearing a module that would take a locked module off its slots.
    [HarmonyPatch(nameof(LoadoutItemSelectionManager.HandleModuleItemSelected))]
    [HarmonyPrefix]
    private static bool HandleModuleItemSelectedPrefix(LoadoutItemSelectionManager __instance, ModuleItemData moduleData)
    {
        if (__instance._loadoutData == null)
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
}
