using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI;
using UI.TacMap;

namespace MercHavoc.Plugin.Patches;

/// <summary>Has the tac map opened at the size of <see cref="TacMapWindow" />, with its marks at that scale.</summary>
[HarmonyPatch(typeof(TacMapHandler))]
[Feature(TacMapWindow.FeatureName)]
internal static class TacMapHandlerPatch
{
    [HarmonyPostfix]
    [HarmonyPatch(nameof(TacMapHandler.CalculateImageScale))]
    private static void CalculateImageScalePostfix(TacMapHandler __instance, ref float __result) => __result = TacMapWindow.ScaleOf(__instance, __result);

    [HarmonyPostfix]
    [HarmonyPatch(nameof(TacMapHandler.EnableMap))]
    private static void EnableMapPostfix(TacMapHandler __instance, bool enable)
    {
        try
        {
            TacMapWindow.Toggled(__instance, enable);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not fit the tac map's window", e);
        }
    }
}
