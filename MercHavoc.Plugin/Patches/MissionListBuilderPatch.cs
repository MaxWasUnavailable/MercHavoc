using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Contracts;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Lists contracts instead of the game's missions in the strategic map's mission lists while the map is the contract
///     board (<see cref="ContractPopup.Build" />).
/// </summary>
[HarmonyPatch(typeof(MissionListBuilder), nameof(MissionListBuilder.BuildList))]
[Feature(ContractBoardMap.FeatureName)]
internal static class MissionListBuilderPatch
{
    [HarmonyPostfix]
    private static void BuildListPostfix(MissionListBuilder __instance)
    {
        if (!ContractBoardMap.Applies || !SessionFlow.InHub)
            return;

        try
        {
            ContractPopup.Build(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to list the contracts in the mission list", e);
        }
    }
}
