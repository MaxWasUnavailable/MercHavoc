using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Hub;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Keeps a mission from launching while the outfit's selected unit is in work (see <see cref="UnitBay.DeployRefusal" />).</summary>
[HarmonyPatch(typeof(SceneLoadManager), nameof(SceneLoadManager.LoadMissionScene))]
[Feature(UnitBay.FeatureName)]
internal static class SceneLoadManagerPatch
{
    // Skips the mission load, which every launch and replay goes through, so a unit in work doesn't deploy.
    [HarmonyPrefix]
    private static bool LoadMissionScenePrefix()
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return true;

        try
        {
            var refusal = UnitBay.DeployRefusal();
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
            MercHavocPlugin.Log.Error("Failed to check whether the selected unit can deploy; the mission launches", e);
            return true;
        }
    }
}
