using System;
using HarmonyLib;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.MissionEnd;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     The escape menu's Exit during a contract's mission in merc mode records the Exit's ending
///     (<see cref="ContractRun.RecordExit" />), then ends the mission through its end screen (<see cref="MissionAbandon" />)
///     when that feature is available. Its own feature, so the ending is recorded also when the end screen's is disabled.
/// </summary>
[HarmonyPatch(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager.Exit))]
internal static class UiEscapeMenuManagerPatch
{
    // Skipping prefix: the game's Exit leaves the mission at once (PlayerExitHandler.ExitMission); a contract's mission
    // shows its end screen instead, whose Return to Base leaves. The game's Exit runs when the screen can't show, and the
    // contract settles with the ending recorded here.
    [HarmonyPrefix]
    private static bool ExitPrefix(UiEscapeMenuManager __instance)
    {
        try
        {
            if (!MercMode.State.IsActive || !ContractRun.Playing)
                return true;
            ContractRun.RecordExit();
            return !MissionAbandon.Applies || !MissionAbandon.Show(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("The escape menu's Exit failed for the contract's mission; leaving the mission", e);
            return true;
        }
    }
}
