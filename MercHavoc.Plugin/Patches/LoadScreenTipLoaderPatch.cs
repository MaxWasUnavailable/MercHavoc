using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;

namespace MercHavoc.Plugin.Patches;

/// <summary>Has the loading screen show the tip of <see cref="LoadingTips" />, as the only one it can pick.</summary>
[HarmonyPatch(typeof(LoadScreenTipLoader), nameof(LoadScreenTipLoader.SetLoadTip))]
[Feature("Loading tips")]
[RequiresMember(typeof(LoadScreenTipLoader), nameof(LoadScreenTipLoader._tips))]
internal static class LoadScreenTipLoaderPatch
{
    [HarmonyPrefix]
    private static void SetLoadTipPrefix(LoadScreenTipLoader __instance)
    {
        try
        {
            if (__instance._tips is { Count: > 0 } tips && LoadingTips.Next(tips) is { } tip)
                __instance._tips = [tip];
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to pick a loading tip; the game picks one of its own", e);
        }
    }
}
