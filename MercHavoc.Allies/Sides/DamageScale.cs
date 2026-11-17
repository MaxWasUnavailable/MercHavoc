using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Allies.Sides;

/// <summary>
///     Scales the damage the game's damage dealers below an object deal, in their serialized fields
///     (<see cref="DamageFactor" />): projectile hits (<see cref="ProjectileHitHandler" />, which bullets, hitscan rounds,
///     grenades and plasma bolts hit through), a plasma bolt's dissipation per second
///     (<see cref="PlasmaProjectileHandler" />, so it keeps the same share of its damage over its flight), explosions
///     (<see cref="ExplosionHandler" />), beam projectiles (<see cref="BeamProjectileHandler" />) and beam weapons
///     (<see cref="BeamWeaponHandler" />). Player weapons carry their damage only there: no item or mount modifier changes
///     it. A dissipating plasma bolt's damage is rounded up to a whole number each tick, so a scaled bolt can deal up to 1
///     more than its share. Only objects owned by one vehicle may be scaled, never the shared prefab assets.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(ProjectileHitHandler), nameof(ProjectileHitHandler._damage))]
[RequiresMember(typeof(PlasmaProjectileHandler), nameof(PlasmaProjectileHandler._damageDissipationRate))]
[RequiresMember(typeof(ExplosionHandler), nameof(ExplosionHandler._explosionDamage))]
[RequiresMember(typeof(BeamProjectileHandler), nameof(BeamProjectileHandler._damage))]
[RequiresMember(typeof(BeamWeaponHandler), nameof(BeamWeaponHandler._damage))]
internal static class DamageScale
{
    /// <summary>The self-check feature of AI vehicle damage scaling.</summary>
    public const string FeatureName = "AI vehicle damage";

    /// <summary>True if the damage fields passed the self-check.</summary>
    public static bool IsAvailable => Features.IsEnabled(typeof(DamageScale));

    /// <summary>
    ///     Multiplies the damage of every damage dealer below <paramref name="roots" /> by <paramref name="factor" />;
    ///     returns how many of each kind it scaled, for the log.
    /// </summary>
    public static string Apply(IEnumerable<GameObject> roots, double factor)
    {
        var counts = new Dictionary<string, int>();
        foreach (var root in roots)
        {
            Scale<ProjectileHitHandler>(root, counts, hit => hit._damage = DamageFactor.Scale(hit._damage, factor));
            Scale<PlasmaProjectileHandler>(root, counts, plasma => plasma._damageDissipationRate = DamageFactor.Scale(plasma._damageDissipationRate, factor));
            Scale<ExplosionHandler>(root, counts, explosion => explosion._explosionDamage = DamageFactor.ScaleWhole(explosion._explosionDamage, factor));
            Scale<BeamProjectileHandler>(root, counts, beam => beam._damage = DamageFactor.ScaleWhole(beam._damage, factor));
            Scale<BeamWeaponHandler>(root, counts, beam => beam._damage = DamageFactor.Scale(beam._damage, factor));
        }

        return string.Join(", ", counts.Select(c => $"{c.Value} {c.Key}"));
    }

    private static void Scale<T>(GameObject root, Dictionary<string, int> counts, Action<T> scale) where T : Component
    {
        var components = root.GetComponentsInChildren<T>(true);
        foreach (var component in components)
            scale(component);
        if (components.Length > 0)
            counts[typeof(T).Name] = counts.TryGetValue(typeof(T).Name, out var scaled) ? scaled + components.Length : components.Length;
    }
}
