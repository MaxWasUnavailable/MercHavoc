using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Items;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Weapons;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>
///     A weapon mounted on an AI vehicle, with its <see cref="Stats" /> read from its components as fitted and those of the
///     prefab it fires:
///     <list type="bullet">
///         <item>
///             reach: a beam's range; the range of a hitscan round or a beam projectile; how far a bolt, grenade, rocket or
///             missile flies in its life (<see cref="ProjectileFlight" />, without its random variation), at most to the distance
///             it goes off at by itself or the longest its weapon sets it off at (<see cref="DynamicWeaponRange" />); no limit
///             for any other projectile;
///         </item>
///         <item>
///             damage: that of a shot and of everything its projectiles set off, once each (<see cref="DamageDealer" />), at
///             the rate the weapon fires its magazines (<see cref="MagazineCycle" />).
///         </item>
///     </list>
///     Its traverse is that of the turrets between it and the hull: all the way round when one of them turns all the way
///     round, else the sum of their limits either side (<see cref="TurretHandler" />), and none for a weapon fixed to the hull.
/// </summary>
[Feature(AiVehicles.FeatureName)]
[RequiresMember(typeof(TurretHandler), nameof(TurretHandler._angleLimitLeft))]
[RequiresMember(typeof(TurretHandler), nameof(TurretHandler._angleLimitRight))]
[RequiresMember(typeof(BeamWeaponHandler), nameof(BeamWeaponHandler._fireDistance))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._bulletPrefab))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._bulletCount))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._salvoCount))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.EnableDynamicRange))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.DynamicRange))]
[RequiresMember(typeof(DynamicWeaponRange), nameof(DynamicWeaponRange._maxRange))]
[RequiresMember(typeof(HitscanProjectileHandler), nameof(HitscanProjectileHandler._distance))]
[RequiresMember(typeof(BeamProjectileHandler), nameof(BeamProjectileHandler._beamDistance))]
[RequiresMember(typeof(BasicProjectileHandler), nameof(BasicProjectileHandler._speed))]
[RequiresMember(typeof(BasicProjectileHandler), nameof(BasicProjectileHandler._maxLifeSpan))]
[RequiresMember(typeof(GrenadeProjectileHandler), nameof(GrenadeProjectileHandler._speed))]
[RequiresMember(typeof(GrenadeProjectileHandler), nameof(GrenadeProjectileHandler._deceleration))]
[RequiresMember(typeof(GrenadeProjectileHandler), nameof(GrenadeProjectileHandler._maxLifeSpan))]
[RequiresMember(typeof(GrenadeProjectileHandler), nameof(GrenadeProjectileHandler._hasMaxDistance))]
[RequiresMember(typeof(GrenadeProjectileHandler), nameof(GrenadeProjectileHandler._maxDistance))]
[RequiresMember(typeof(PlasmaProjectileHandler), nameof(PlasmaProjectileHandler._speed))]
[RequiresMember(typeof(PlasmaProjectileHandler), nameof(PlasmaProjectileHandler._deceleration))]
[RequiresMember(typeof(PlasmaProjectileHandler), nameof(PlasmaProjectileHandler._dissipation))]
[RequiresMember(typeof(PlasmaProjectileHandler), nameof(PlasmaProjectileHandler._dissipationDelay))]
[RequiresMember(typeof(PlasmaProjectileHandler), nameof(PlasmaProjectileHandler._maxLifeSpan))]
internal sealed class MountedWeapon
{
    private readonly Transform _muzzle;
    private readonly List<TurretHandler> _turrets = [];
    private readonly bool _turnsRound;
    private readonly float _halfWidth;

    /// <summary>
    ///     The weapon <paramref name="handler" /> controls, with its stats as they are now, on a vehicle whose body is
    ///     <paramref name="hull" />.
    /// </summary>
    public MountedWeapon(PlayerWeaponHandler handler, Transform hull)
    {
        Handler = handler;
        for (var part = handler.transform; part != null && part != hull; part = part.parent)
            foreach (var turret in part.GetComponents<TurretHandler>())
            {
                var traverse = turret._angleLimitLeft + turret._angleLimitRight;
                _turnsRound |= traverse >= 360;
                _turrets.Add(turret);
                _halfWidth += traverse / 2f;
            }

        var projectile = handler.GetComponent<ProjectileWeaponHandler>();
        var beam = handler.GetComponent<BeamWeaponHandler>();
        var muzzle = projectile != null ? projectile.Firepoint : beam != null ? beam.Firepoint : null;
        _muzzle = muzzle == null ? handler.transform : muzzle;
        var prefab = projectile == null ? null : projectile._bulletPrefab;
        Stats = new AiWeapon(
            projectile != null ? Reach(projectile, prefab) : beam != null ? beam._fireDistance : float.PositiveInfinity,
            projectile != null ? Damage(prefab) * Rate(handler, projectile) : beam != null ? Damage(beam.gameObject) * Rate(handler, beam) : 0f);
    }

    /// <summary>The weapon's handler.</summary>
    public PlayerWeaponHandler Handler { get; }

    /// <summary>How far the weapon reaches and how much damage it deals.</summary>
    public AiWeapon Stats { get; }

    /// <summary>The shots the weapon fired.</summary>
    public int Shots { get; set; }

    /// <summary>True while the weapon is there to fire; false once it is destroyed or switched off.</summary>
    public bool IsActive => Handler != null && Handler.isActiveAndEnabled;

    /// <summary>True if <paramref name="target" /> is within the weapon's reach.</summary>
    public bool Reaches(Collider2D target)
    {
        var from = (Vector2)_muzzle.position;
        return (target.ClosestPoint(from) - from).magnitude <= Stats.Reach;
    }

    /// <summary>
    ///     The weapon's traverse with <paramref name="target" /> placed in it; null for a weapon that turns all the way round.
    /// </summary>
    public NarrowMount? Traverse(Vector2 target)
    {
        if (_turnsRound)
            return null;
        // How far the turrets stand from the middle of their limits, which the weapon's aim is turned by.
        var turned = 0f;
        foreach (var turret in _turrets)
            turned += Mathf.DeltaAngle(0f, turret.transform.localEulerAngles.z) - (turret._angleLimitLeft - turret._angleLimitRight) / 2f;

        var mount = Handler.transform;
        var middle = Vector2.SignedAngle(Vector2.right, mount.right) - turned;
        var bearing = Vector2.SignedAngle(Vector2.right, target - (Vector2)mount.position);
        return new NarrowMount(Mathf.DeltaAngle(middle, bearing), _halfWidth, Stats.Damage);
    }

    private static float Reach(ProjectileWeaponHandler weapon, GameObject? prefab)
    {
        var reach = prefab == null ? float.PositiveInfinity : Reach(prefab);
        return weapon.EnableDynamicRange ? Mathf.Min(reach, weapon.DynamicRange._maxRange) : reach;
    }

    private static float Reach(GameObject projectile)
    {
        if (projectile.TryGetComponent<HitscanProjectileHandler>(out var hitscan))
            return hitscan._distance;
        if (projectile.TryGetComponent<BeamProjectileHandler>(out var beam))
            return beam._beamDistance;
        if (projectile.TryGetComponent<GrenadeProjectileHandler>(out var grenade))
        {
            var flight = ProjectileFlight.Distance(grenade._speed, grenade._deceleration, grenade._maxLifeSpan);
            return grenade._hasMaxDistance ? Mathf.Min(flight, grenade._maxDistance) : flight;
        }

        if (projectile.TryGetComponent<PlasmaProjectileHandler>(out var plasma))
            return ProjectileFlight.Distance(plasma._speed, plasma._dissipation ? plasma._deceleration : 0f, plasma._maxLifeSpan, plasma._dissipationDelay);
        if (projectile.TryGetComponent<BasicProjectileHandler>(out var basic))
            return ProjectileFlight.Distance(basic._speed, 0f, basic._maxLifeSpan);
        return float.PositiveInfinity;
    }

    // A plasma bolt's dissipation is damage it loses, not deals.
    private static float Damage(GameObject? fired) =>
        fired == null || !DamageScale.IsAvailable
            ? 0f
            : PrefabReferences.Reachable(fired).SelectMany(DamageDealer.Below).Where(dealer => dealer.Kind != nameof(PlasmaProjectileHandler)).Sum(dealer => dealer.Damage);

    private static float Rate(PlayerWeaponHandler handler, ProjectileWeaponHandler weapon)
    {
        var roundsPerShot = WeaponRounds.TakesOnePerProjectile(weapon) ? Math.Max(1, weapon._salvoCount) : 1;
        return weapon._salvoCount * weapon._bulletCount *
               MagazineCycle.ShotsPerSecond(handler.MaxAmmo, roundsPerShot, weapon.ShotIntervalSeconds, handler.GetReloadTime());
    }

    private static float Rate(PlayerWeaponHandler handler, BeamWeaponHandler beam) =>
        MagazineCycle.ShotsPerSecond(handler.MaxAmmo, 1, beam.Firerate, handler.GetReloadTime());
}
