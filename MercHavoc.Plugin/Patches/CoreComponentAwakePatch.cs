using HarmonyLib;
using MercHavoc.Plugin.Contracts;
using Units.ComponentSystem;

namespace MercHavoc.Plugin.Patches;

/// <summary>Has <see cref="EnemyUnits" /> know each core as it comes to life, which no game event tells.</summary>
[HarmonyPatch(typeof(CoreComponent), nameof(CoreComponent.Awake))]
internal static class CoreComponentAwakePatch
{
    [HarmonyPostfix]
    private static void AwakePostfix(CoreComponent __instance) => EnemyUnits.Add(__instance);
}
