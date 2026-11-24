using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Allies.Sides;

/// <summary>
///     A game component that deals damage, by its serialized damage field: projectile hits
///     (<see cref="ProjectileHitHandler" />, which bullets, hitscan rounds, grenades and plasma bolts hit through), a plasma
///     bolt's dissipation per second (<see cref="PlasmaProjectileHandler" />, so it keeps the same share of its damage over
///     its flight), explosions (<see cref="ExplosionHandler" />), beam projectiles (<see cref="BeamProjectileHandler" />)
///     and beam weapons (<see cref="BeamWeaponHandler" />). Player weapons carry their damage only there: no item or mount
///     modifier changes it. A dissipating plasma bolt's damage is rounded up to a whole number each tick, so a scaled bolt
///     can deal up to 1 more than its share.
/// </summary>
[Feature(DamageScale.FeatureName)]
[RequiresMember(typeof(ProjectileHitHandler), nameof(ProjectileHitHandler._damage))]
[RequiresMember(typeof(PlasmaProjectileHandler), nameof(PlasmaProjectileHandler._damageDissipationRate))]
[RequiresMember(typeof(ExplosionHandler), nameof(ExplosionHandler._explosionDamage))]
[RequiresMember(typeof(BeamProjectileHandler), nameof(BeamProjectileHandler._damage))]
[RequiresMember(typeof(BeamWeaponHandler), nameof(BeamWeaponHandler._damage))]
public sealed class DamageDealer
{
    private readonly Component _component;
    private readonly Func<float> _read;
    private readonly Action<double> _scale;

    private DamageDealer(Component component, Func<float> read, Action<double> scale)
    {
        _component = component;
        _read = read;
        _scale = scale;
    }

    /// <summary>The component type's name.</summary>
    public string Kind => _component.GetType().Name;

    /// <summary>The damage as the component stands.</summary>
    public float Damage => _read();

    /// <summary>The damage dealers below <paramref name="root" />, active or not.</summary>
    public static IReadOnlyList<DamageDealer> Below(GameObject root) =>
    [
        .. Below<ProjectileHitHandler>(root, hit => hit._damage, (hit, factor) => hit._damage = DamageFactor.Scale(hit._damage, factor)),
        .. Below<PlasmaProjectileHandler>(root, plasma => plasma._damageDissipationRate,
            (plasma, factor) => plasma._damageDissipationRate = DamageFactor.Scale(plasma._damageDissipationRate, factor)),
        .. Below<ExplosionHandler>(root, explosion => explosion._explosionDamage,
            (explosion, factor) => explosion._explosionDamage = DamageFactor.ScaleWhole(explosion._explosionDamage, factor)),
        .. Below<BeamProjectileHandler>(root, beam => beam._damage, (beam, factor) => beam._damage = DamageFactor.ScaleWhole(beam._damage, factor)),
        .. Below<BeamWeaponHandler>(root, beam => beam._damage, (beam, factor) => beam._damage = DamageFactor.Scale(beam._damage, factor))
    ];

    /// <summary>Multiplies the damage by <paramref name="factor" />; true if that changed it, which rounding can prevent for a whole number.</summary>
    public bool Scale(double factor)
    {
        var damage = Damage;
        _scale(factor);
        return Damage != damage;
    }

    private static IEnumerable<DamageDealer> Below<T>(GameObject root, Func<T, float> read, Action<T, double> scale) where T : Component =>
        root.GetComponentsInChildren<T>(true).Select(component => new DamageDealer(component, () => read(component), factor => scale(component, factor)));
}
