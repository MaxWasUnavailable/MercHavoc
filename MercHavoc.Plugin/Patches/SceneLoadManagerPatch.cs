using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Hub;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Keeps a mission from launching in merc mode without a contract (<see cref="ContractOnlyMissions.Refusal" />) or
///     while the outfit's selected unit can't deploy (<see cref="UnitBay.DeployRefusal" />).
/// </summary>
[HarmonyPatch(typeof(SceneLoadManager), nameof(SceneLoadManager.LoadMissionScene))]
[Feature(UnitBay.FeatureName)]
internal static class SceneLoadManagerPatch
{
    // Skips the mission load, which every launch goes through, so a mission without a contract or a unit that can't deploy doesn't load.
    [HarmonyPrefix]
    private static bool LoadMissionScenePrefix()
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return true;

        try
        {
            var refusal = ContractOnlyMissions.Refusal() ?? UnitBay.DeployRefusal();
            if (refusal == null)
                return true;

            MercHavocPlugin.Log.Warn($"Mission launch refused: {refusal}");
            var hub = HubMenu.Instance;
            if (hub != null)
                hub.Notify(refusal);
            return false;
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to check whether the mission can launch; it launches", e);
            return true;
        }
    }
}
