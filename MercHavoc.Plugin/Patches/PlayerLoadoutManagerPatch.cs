using System;
using System.Collections.Generic;
using DataManager;
using HarmonyLib;
using ManagerData;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Swaps the outfit's active unit into the active loadout in place of the game's default vehicle
///     (<see cref="UnitBay.SwapInActive(PlayerLoadoutManager)" />), and leaves removed weapon mounts out of the default
///     weapon groups.
/// </summary>
[HarmonyPatch(typeof(PlayerLoadoutManager))]
[Feature(UnitBay.FeatureName)]
internal static class PlayerLoadoutManagerPatch
{
    [HarmonyPatch(nameof(PlayerLoadoutManager.Start))]
    [HarmonyPostfix]
    private static void StartPostfix(PlayerLoadoutManager __instance)
    {
        try
        {
            UnitBay.SwapInActive(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to swap in the outfit's active unit; the vehicle builder keeps the default vehicle", e);
        }
    }

    [HarmonyPatch(nameof(PlayerLoadoutManager.GetDefaultWeaponGroups))]
    [HarmonyPostfix]
    private static void GetDefaultWeaponGroupsPostfix(List<PlayerLoadoutData.WeaponGroup> __result, VehicleItemData vehicleItemData)
    {
        try
        {
            RemovedMounts.Strip(__result, vehicleItemData);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to leave removed weapon mounts out of the default weapon groups", e);
        }
    }
}
