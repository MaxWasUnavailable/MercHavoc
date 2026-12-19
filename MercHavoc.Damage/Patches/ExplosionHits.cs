using Combat;
using MercHavoc.Common.Requirements;
using MercHavoc.Damage.Core;

namespace MercHavoc.Damage.Patches;

/// <summary>
///     Applies the <see cref="ExplosionHitFilter" /> to vehicles with sections: an explosion damages such a vehicle's
///     pooled health by at most one hit, however many of its hitboxes (hull and sections) it overlaps, still damages each
///     overlapped section by its part of what passed the pooled shield on the first hit, and gives the sections that share hull hits one hull hit if it overlaps
///     the hull. Vehicles without sections are untouched.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._healthHandler))]
internal static class ExplosionHits
{
    /// <summary>The self-check feature of explosion hit filtering.</summary>
    public const string FeatureName = "Explosion hit filtering";

    /// <summary>The filter, scoped by the explosion patch.</summary>
    public static ExplosionHitFilter Filter { get; } = new();

    /// <summary>The number of hits dropped or reduced since the game started.</summary>
    public static int Filtered { get; private set; }

    /// <summary>
    ///     Whether the game should apply a hit on <paramref name="hit" />: a hit reduced to the section is applied to it
    ///     here, and a hull hit reduced to the rest of a hit goes through with <paramref name="damage" /> lowered to it.
    /// </summary>
    public static bool Admit(HitHandler hit, ref float damage, DamageType type)
    {
        var pooled = hit._healthHandler;
        var vehicle = pooled == null ? null : SectionDamage.Of(pooled);
        if (vehicle == null)
            return true;

        var section = WeaponSection.OfHitbox(hit);
        var passed = vehicle.Shield(type).PassedShare(damage);
        var route = section == null ? Filter.HullHit(vehicle, passed) : Filter.SectionHit(vehicle, section.PassThrough, passed);
        switch (route.Route)
        {
            case HitRoute.SectionOnly:
                Filtered++;
                section!.AbsorbPassed(damage * (float)route.PassedShare, type);
                return false;
            case HitRoute.HullRemainder:
                Filtered++;
                damage *= (float)route.PooledShare;
                return true;
            case HitRoute.Skip:
                Filtered++;
                return false;
            default:
                return true;
        }
    }
}
