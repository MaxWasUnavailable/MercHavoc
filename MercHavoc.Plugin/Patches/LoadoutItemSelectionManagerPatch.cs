using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;
using UI.VehicleBuilder;

namespace MercHavoc.Plugin.Patches;

/// <summary>Turns picking a chassis in the vehicle builder into selecting the outfit's unit of that chassis.</summary>
[HarmonyPatch(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager.HandleVehicleSelection))]
[Feature(UnitBay.FeatureName)]
internal static class LoadoutItemSelectionManagerPatch
{
    // Skips the switch to a chassis the outfit has no unit of: the game would carry the current weapons over to it.
    [HarmonyPrefix]
    private static bool HandleVehicleSelectionPrefix(VehicleItemData vehicleItem)
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return true;

        try
        {
            return UnitBay.SwitchToChassis(vehicleItem);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to switch the outfit's selected unit; the vehicle builder switches chassis as in vanilla", e);
            return true;
        }
    }
}
