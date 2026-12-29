using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Has a drop pod that opens only on clear ground not open on water either.</summary>
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler._collisionLayers))]
[HarmonyPatch(typeof(DropPodHandler), nameof(DropPodHandler.Awake))]
internal static class DropPodHandlerPatch
{
    private static void Postfix(DropPodHandler __instance)
    {
        if (__instance._collisionLayers != 0)
            __instance._collisionLayers |= 1 << MapLayers.Water;
    }
}
