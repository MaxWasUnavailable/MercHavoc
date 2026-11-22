using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Leaves removed weapon mounts out of the vehicle builder's weapon groups panel.</summary>
[HarmonyPatch(typeof(WeaponGroupPanel), nameof(WeaponGroupPanel.BuildList), new Type[0])]
[Feature(UnitBay.FeatureName)]
internal static class WeaponGroupPanelPatch
{
    [HarmonyPostfix]
    private static void BuildListPostfix(WeaponGroupPanel __instance)
    {
        try
        {
            BuilderMounts.HideColumns(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to hide removed weapon mounts in the weapon groups panel", e);
        }
    }
}
