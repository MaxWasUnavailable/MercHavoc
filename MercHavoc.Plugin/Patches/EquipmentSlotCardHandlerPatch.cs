using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;
using UI.VehicleBuilder;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Shows the active unit's locked weapon mounts as locked and hides removed ones, and keeps both from being picked;
///     adds the stats shown while the pointer is over a fitted weapon.
/// </summary>
[HarmonyPatch(typeof(EquipmentSlotCardHandler))]
[Feature(UnitBay.FeatureName)]
internal static class EquipmentSlotCardHandlerPatch
{
    [HarmonyPatch(nameof(EquipmentSlotCardHandler.SetSlotInformation))]
    [HarmonyPostfix]
    private static void SetSlotInformationPostfix(EquipmentSlotCardHandler __instance)
    {
        try
        {
            BuilderLocks.Show(__instance);
            BuilderMounts.Show(__instance);
            BuilderSlotStats.Attach(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to set up a weapon slot in the vehicle builder", e);
        }
    }

    // Skips picking a locked or removed slot: picking opens the slot's item list, from which its item could be replaced
    // or removed, or an item fitted to a removed mount.
    [HarmonyPatch(nameof(EquipmentSlotCardHandler.Select))]
    [HarmonyPrefix]
    private static bool SelectPrefix(EquipmentSlotCardHandler __instance)
    {
        try
        {
            return !BuilderLocks.Locks(__instance) && !BuilderMounts.Removes(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to check a vehicle builder slot for a locked item or a removed mount; it can be picked", e);
            return true;
        }
    }
}
