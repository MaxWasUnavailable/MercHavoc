using System;
using System.Collections;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Maps;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Has the loading of a contract's mission wait for the units of other maps its force fields (<see cref="UnitImports" />) and
///     its map places (<see cref="PieceImports" />).
/// </summary>
[HarmonyPatch(typeof(SceneLoadManager), nameof(SceneLoadManager.LoadLevelAsync))]
[Feature(UnitImports.FeatureName)]
internal static class SceneLoadManagerImportPatch
{
    // The method is an iterator: nothing is loaded until its result is enumerated.
    [HarmonyPostfix]
    private static void LoadLevelAsyncPostfix(MissionData missionData, ref IEnumerator __result)
    {
        try
        {
            __result = PieceImports.BeforeMission(UnitImports.BeforeMission(__result, missionData.MapData.MissionScene));
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to import units before the mission loads", e);
        }
    }
}
