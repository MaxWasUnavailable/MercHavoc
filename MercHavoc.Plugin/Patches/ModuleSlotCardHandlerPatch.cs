using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;
using UI.VehicleBuilder;

namespace MercHavoc.Plugin.Patches;

/// <summary>Shows the module slots the selected unit's locked modules cover as locked and keeps them from being picked.</summary>
[HarmonyPatch(typeof(ModuleSlotCardHandler))]
[Feature(UnitBay.FeatureName)]
internal static class ModuleSlotCardHandlerPatch
{
    [HarmonyPatch(nameof(ModuleSlotCardHandler.Configure))]
    [HarmonyPostfix]
    private static void ConfigurePostfix(ModuleSlotCardHandler __instance)
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return;

        try
        {
            BuilderLocks.Show(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to show a locked module slot in the vehicle builder", e);
        }
    }

    // Skips picking a locked module slot: picking opens the module list with its clear row.
    [HarmonyPatch(nameof(ModuleSlotCardHandler.Select))]
    [HarmonyPrefix]
    private static bool SelectPrefix(ModuleSlotCardHandler __instance)
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return true;

        try
        {
            return !BuilderLocks.Locks(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to check a vehicle builder module slot for a locked module; it can be picked", e);
            return true;
        }
    }
}
