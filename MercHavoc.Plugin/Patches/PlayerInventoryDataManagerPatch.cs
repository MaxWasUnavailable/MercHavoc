using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Patches;

/// <summary>Stops vanilla resources from being credited after a mission in merc mode.</summary>
[Feature(VanillaProgression.RewardsFeature)]
[HarmonyPatch(typeof(PlayerInventoryDataManager), nameof(PlayerInventoryDataManager.HandleMissionReward))]
internal static class PlayerInventoryDataManagerPatch
{
    // Skipping prefix: merc mode has no vanilla resources, so the whole crediting step is dropped.
    [HarmonyPrefix]
    private static bool HandleMissionRewardPrefix() => !MercMode.State.IsActive;
}
