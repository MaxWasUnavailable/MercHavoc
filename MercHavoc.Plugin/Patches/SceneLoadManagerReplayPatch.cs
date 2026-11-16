using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;

namespace MercHavoc.Plugin.Patches;

/// <summary>Turns a replay in merc mode into a return to base (see <see cref="ContractOnlyMissions" />).</summary>
[HarmonyPatch(typeof(SceneLoadManager), nameof(SceneLoadManager.ReplayMission))]
[Feature(ContractRun.FeatureName)]
internal static class SceneLoadManagerReplayPatch
{
    // Skips the replay: the contract settles as its mission is left, so the replayed mission would run without one.
    [HarmonyPrefix]
    private static bool ReplayMissionPrefix()
    {
        if (!ContractOnlyMissions.Applies)
            return true;

        try
        {
            ContractOnlyMissions.ReturnToBase();
            return false;
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to return to base instead of replaying the mission", e);
            return true;
        }
    }
}
