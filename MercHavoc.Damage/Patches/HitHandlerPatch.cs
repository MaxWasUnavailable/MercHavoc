using System;
using Combat;
using HarmonyLib;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Damage.Patches;

/// <summary>Filters the hits an explosion deals to vehicles with sections (see <see cref="ExplosionHits" />).</summary>
[HarmonyPatch(typeof(HitHandler), nameof(HitHandler.HandleHit), typeof(float), typeof(DamageType), typeof(bool), typeof(float))]
[Feature(ExplosionHits.FeatureName)]
internal static class HitHandlerPatch
{
    // Skipping prefix: the game deals an explosion's damage once per overlapped hit handler, so a vehicle whose hull and
    // section hitboxes share one pooled health would lose it twice. A repeated hit is dropped, or reduced to the section's
    // part, or let through with its damage lowered to the rest of a hull hit.
    [HarmonyPrefix]
    private static bool HandleHitPrefix(HitHandler __instance, ref float damage, DamageType dType)
    {
        if (!ExplosionHits.Filter.InExplosion)
            return true;

        try
        {
            return ExplosionHits.Admit(__instance, ref damage, dType);
        }
        catch (Exception e)
        {
            SectionDamage.Logger.Error("Failed to filter an explosion hit; the game applies it", e);
            return true;
        }
    }
}
