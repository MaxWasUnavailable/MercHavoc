using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI.Native.MissionEnd;

namespace MercHavoc.Plugin.Patches;

/// <summary>Turns the mission end screen into the contract's debrief in merc mode (<see cref="MissionEndScreen.Show" />).</summary>
[HarmonyPatch(typeof(RewardPanelHandler), nameof(RewardPanelHandler.LoadRewardsPanel))]
[Feature(MissionEndScreen.FeatureName)]
[RequiresMember(typeof(RewardPanelHandler), nameof(RewardPanelHandler._rewardPanelLoaded))]
internal static class RewardPanelHandlerPatch
{
    // True when this call has nothing to take over: outside a contract's mission, or the screen loaded by an earlier call.
    [HarmonyPrefix]
    private static void LoadRewardsPanelPrefix(RewardPanelHandler __instance, out bool __state) =>
        __state = !MissionEndScreen.Applies || __instance._rewardPanelLoaded;

    [HarmonyPostfix]
    private static void LoadRewardsPanelPostfix(RewardPanelHandler __instance, bool __state)
    {
        if (__state || !__instance._rewardPanelLoaded)
            return;

        try
        {
            MissionEndScreen.Show(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to show the contract's debrief on the mission end screen", e);
        }
    }
}
