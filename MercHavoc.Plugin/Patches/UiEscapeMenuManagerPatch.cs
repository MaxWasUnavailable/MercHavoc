using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI.Native.MissionEnd;

namespace MercHavoc.Plugin.Patches;

/// <summary>The escape menu's Exit abandons a contract's mission through its end screen in merc mode (<see cref="MissionAbandon" />).</summary>
[HarmonyPatch(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager.Exit))]
[Feature(MissionAbandon.FeatureName)]
internal static class UiEscapeMenuManagerPatch
{
    // Skipping prefix: the game's Exit leaves the mission at once (PlayerExitHandler.ExitMission); a contract's mission
    // shows its end screen instead, whose Return to Base leaves. The game's Exit runs when the screen can't show.
    [HarmonyPrefix]
    private static bool ExitPrefix(UiEscapeMenuManager __instance)
    {
        try
        {
            return !MissionAbandon.Applies || !MissionAbandon.Show(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to show the mission end screen for the escape menu's Exit; leaving the mission", e);
            return true;
        }
    }
}
