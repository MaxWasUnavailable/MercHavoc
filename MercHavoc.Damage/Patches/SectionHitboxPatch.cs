using System;
using System.Linq;
using Combat;
using HarmonyLib;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Damage.Patches;

/// <summary>
///     Splits each hit on a section's hitbox between the section and the vehicle's pooled health
///     (<see cref="WeaponSection.Absorb" />). <c>HandleHealthHandlerHit</c> is the pooled path both <c>HandleHit</c>
///     overloads take; other hit handlers return after one lookup.
/// </summary>
[HarmonyPatch(typeof(HitHandler), nameof(HitHandler.HandleHealthHandlerHit))]
[Feature(SectionDamage.FeatureName)]
internal static class SectionHitboxPatch
{
    /// <summary>True if Harmony applied the prefix; without it a section hitbox would pass every hit to the pooled health alone.</summary>
    public static bool IsApplied
    {
        get
        {
            var target = AccessTools.Method(typeof(HitHandler), nameof(HitHandler.HandleHealthHandlerHit));
            return target != null && Harmony.GetPatchInfo(target)?.Prefixes
                .Any(prefix => prefix.PatchMethod.DeclaringType == typeof(SectionHitboxPatch)) == true;
        }
    }

    // A prefix, since the pooled health must take only its part (what the shield stops and the pass-through part of the
    // rest) before the game applies the hit. It skips the game's method only when that part is 0, so the pooled health
    // isn't charged the game's 0.1 minimum hit.
    [HarmonyPrefix]
    private static bool HandleHealthHandlerHitPrefix(HitHandler __instance, ref float damage, DamageType dType)
    {
        var section = WeaponSection.OfHitbox(__instance);
        if (section == null)
            return true;

        try
        {
            damage = section.Absorb(damage, dType);
            return damage > 0f;
        }
        catch (Exception e)
        {
            SectionDamage.Logger.Error($"Failed to split a hit on section '{section.SectionName}'; the pooled health takes it", e);
            return true;
        }
    }
}
