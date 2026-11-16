using Combat;
using MercHavoc.Common.Requirements;
using MercHavoc.Damage.Core;

namespace MercHavoc.Damage.Patches;

/// <summary>
///     Applies the <see cref="ExplosionHitFilter" /> to vehicles with sections: an explosion damages such a vehicle's
///     pooled health once, however many of its hitboxes (hull and sections) it overlaps, still damages each overlapped
///     section, and gives the sections that share hull hits one hull hit if it overlaps the hull. Vehicles without
///     sections are untouched.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._healthHandler))]
internal static class ExplosionHits
{
    /// <summary>The self-check feature of explosion hit filtering.</summary>
    public const string FeatureName = "Explosion hit filtering";

    /// <summary>The filter, scoped by the explosion patch.</summary>
    public static ExplosionHitFilter Filter { get; } = new();

    /// <summary>The number of hits dropped or reduced to the section alone since the game started.</summary>
    public static int Filtered { get; private set; }

    /// <summary>Whether the game should apply a hit on <paramref name="hit" />; a hit reduced to the section is applied to it here.</summary>
    public static bool Admit(HitHandler hit, float damage, DamageType type)
    {
        var pooled = hit._healthHandler;
        var vehicle = pooled == null ? null : SectionDamage.Of(pooled);
        if (vehicle == null)
            return true;

        WeaponSection? section = null;
        foreach (var candidate in vehicle.Sections)
            if (candidate.Hits == hit)
                section = candidate;

        switch (Filter.Route(vehicle, section != null))
        {
            case HitRoute.SectionOnly:
                Filtered++;
                section!.TakeHit(damage, type);
                return false;
            case HitRoute.HullShareOnly:
                Filtered++;
                vehicle.ShareHullHit(damage, type);
                return false;
            case HitRoute.Skip:
                Filtered++;
                return false;
            default:
                return true;
        }
    }
}
