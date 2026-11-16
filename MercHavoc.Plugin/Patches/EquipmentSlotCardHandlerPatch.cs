using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;
using UI.VehicleBuilder;

namespace MercHavoc.Plugin.Patches;

/// <summary>Shows the selected unit's locked weapon mounts and support slots as locked and keeps them from being picked.</summary>
[HarmonyPatch(typeof(EquipmentSlotCardHandler))]
[Feature(UnitBay.FeatureName)]
internal static class EquipmentSlotCardHandlerPatch
{
    [HarmonyPatch(nameof(EquipmentSlotCardHandler.SetSlotInformation))]
    [HarmonyPostfix]
    private static void SetSlotInformationPostfix(EquipmentSlotCardHandler __instance)
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return;

        try
        {
            BuilderLocks.Show(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to show a locked slot in the vehicle builder", e);
        }
    }

    // Skips picking a locked slot: picking opens the slot's item list, from which its item could be replaced or removed.
    [HarmonyPatch(nameof(EquipmentSlotCardHandler.Select))]
    [HarmonyPrefix]
    private static bool SelectPrefix(EquipmentSlotCardHandler __instance)
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return true;

        try
        {
            return !BuilderLocks.Locks(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to check a vehicle builder slot for a locked item; it can be picked", e);
            return true;
        }
    }
}
