using System;
using DataManager;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Swaps the outfit's selected unit into the active loadout in place of the game's default vehicle.</summary>
[HarmonyPatch(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager.Start))]
[Feature(UnitBay.FeatureName)]
internal static class PlayerLoadoutManagerPatch
{
    [HarmonyPostfix]
    private static void StartPostfix(PlayerLoadoutManager __instance)
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return;

        try
        {
            UnitBay.SwapInSelected(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to swap in the outfit's selected unit; the vehicle builder keeps the default vehicle", e);
        }
    }
}
