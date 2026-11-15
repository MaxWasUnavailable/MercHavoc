using System;
using DataManager;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.Patches;

/// <summary>Opens an outfit's vehicle builder on its first unit instead of the game's default vehicle.</summary>
[HarmonyPatch(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager.Start))]
[Feature(StartingScenarios.FeatureName)]
internal static class PlayerLoadoutManagerPatch
{
    [HarmonyPostfix]
    private static void StartPostfix(PlayerLoadoutManager __instance)
    {
        var company = SessionFlow.ActiveCompany;
        if (!MercMode.State.IsActive || company == null)
            return;

        try
        {
            StartingScenarios.SelectLeadUnit(__instance, company);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to select the outfit's first unit; the vehicle builder keeps the default vehicle", e);
        }
    }
}
