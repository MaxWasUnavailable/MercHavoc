using HarmonyLib;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Damage.Patches;

/// <summary>Scopes <see cref="ExplosionHits.Filter" /> to each <see cref="ExplosionHandler.Explode" /> call, nested explosions included.</summary>
[HarmonyPatch(typeof(ExplosionHandler), nameof(ExplosionHandler.Explode))]
[Feature(ExplosionHits.FeatureName)]
internal static class ExplosionHandlerPatch
{
    [HarmonyPrefix]
    private static void Begin() => ExplosionHits.Filter.Begin();

    // A finalizer, so the scope also ends when the explosion throws; the exception is rethrown unchanged.
    [HarmonyFinalizer]
    private static void End() => ExplosionHits.Filter.End();
}
