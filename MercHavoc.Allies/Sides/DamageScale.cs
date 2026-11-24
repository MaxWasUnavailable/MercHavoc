using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Allies.Sides;

/// <summary>
///     Scales the damage the damage dealers below an object deal (<see cref="DamageDealer" />). Only objects owned by one
///     vehicle or one item variant may be scaled, never the shared prefab assets.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(ProjectileHitHandler), nameof(ProjectileHitHandler._damage))]
[RequiresMember(typeof(PlasmaProjectileHandler), nameof(PlasmaProjectileHandler._damageDissipationRate))]
[RequiresMember(typeof(ExplosionHandler), nameof(ExplosionHandler._explosionDamage))]
[RequiresMember(typeof(BeamProjectileHandler), nameof(BeamProjectileHandler._damage))]
[RequiresMember(typeof(BeamWeaponHandler), nameof(BeamWeaponHandler._damage))]
public static class DamageScale
{
    /// <summary>The self-check feature of damage scaling.</summary>
    public const string FeatureName = "AI vehicle damage";

    /// <summary>True if the damage fields passed the self-check.</summary>
    public static bool IsAvailable => Features.IsEnabled(typeof(DamageScale));

    /// <summary>
    ///     Multiplies the damage of every damage dealer below <paramref name="roots" /> by <paramref name="factor" />;
    ///     returns how many of each kind it scaled, for the log.
    /// </summary>
    public static string Apply(IEnumerable<GameObject> roots, double factor)
    {
        var dealers = roots.SelectMany(DamageDealer.Below).ToList();
        foreach (var dealer in dealers)
            dealer.Scale(factor);
        return string.Join(", ", dealers.GroupBy(dealer => dealer.Kind).Select(kind => $"{kind.Count()} {kind.Key}"));
    }
}
