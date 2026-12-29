using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using ManagerData;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Gunnery;
using MercHavoc.Common.Items;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Tactics;
using MercHavoc.Common.Units;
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
[RequiresMember(typeof(WeaponRecoilHandler), nameof(WeaponRecoilHandler._recoilForce))]
[RequiresMember(typeof(WeaponRecoilHandler), nameof(WeaponRecoilHandler._recoilModifierSet))]
[RequiresMember(typeof(WeaponRecoilHandler), nameof(WeaponRecoilHandler._recoilModifier))]
[RequiresMember(typeof(BeamWeaponHandler), nameof(BeamWeaponHandler._fireDistance))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._bulletPrefab))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._bulletCount))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._salvoCount))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._applyRecoilOnce))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.EnableDynamicRange))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.DynamicRange))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._gameData))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._targetPoint))]
[RequiresMember(typeof(DynamicWeaponRange), nameof(DynamicWeaponRange._maxRange))]
[RequiresMember(typeof(HitscanProjectileHandler), nameof(HitscanProjectileHandler._distance))]
[RequiresMember(typeof(HitscanProjectileHandler), nameof(HitscanProjectileHandler._fallOffStart))]
[RequiresMember(typeof(HitscanProjectileHandler), nameof(HitscanProjectileHandler._fallOffDistance))]
[RequiresMember(typeof(HitscanProjectileHandler), nameof(HitscanProjectileHandler._fallOffAmount))]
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
[RequiresMember(typeof(ExplosionHandler), nameof(ExplosionHandler._damageLayerMask))]
[RequiresMember(typeof(ExplosionHandler), nameof(ExplosionHandler._explosionRadius))]
[RequiresMember(typeof(DynamicWeaponRange), nameof(DynamicWeaponRange._minRange))]
[RequiresMember(typeof(DynamicWeaponRange), nameof(DynamicWeaponRange._distanceSpread))]
internal sealed class MountedWeapon
{
    private readonly Transform _muzzle;
    private readonly List<TurretHandler> _turrets = [];
    private readonly bool _turnsRound;
    private readonly float _halfWidth;
    private readonly float _burstRadius;
    private readonly Flight? _flight;
    private readonly ProjectileWeaponHandler? _ranged;
    private readonly WeaponRecoilHandler? _recoil;
    private readonly float _kicksPerSecond;
    private readonly KickHold _hold = new();
    private GameData? _pointer;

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
        _ranged = projectile != null && projectile.EnableDynamicRange ? projectile : null;
        var beam = handler.GetComponent<BeamWeaponHandler>();
        var muzzle = projectile != null ? projectile.Firepoint : beam != null ? beam.Firepoint : null;
        _muzzle = muzzle == null ? handler.transform : muzzle;
        _recoil = handler.GetComponentInChildren<WeaponRecoilHandler>();
        _kicksPerSecond = projectile != null ? Kicks(projectile) * ShotsPerSecond(handler, projectile, KickHold.Longest)
            : beam != null ? ShotsPerSecond(handler, beam, KickHold.Longest) : 0f;
        var prefab = projectile == null ? null : projectile._bulletPrefab;
        _flight = prefab == null || prefab.GetComponent<MissileGuidance>() != null || prefab.GetComponent<PointerMissileGuidance>() != null ? null : Flight.Of(prefab);
        Stats = new AiWeapon(
            projectile != null ? Reach(projectile, prefab) : beam != null ? beam._fireDistance : float.PositiveInfinity,
            projectile != null ? Damage(prefab) * projectile._salvoCount * projectile._bulletCount * ShotsPerSecond(handler, projectile)
            : beam != null ? Damage(beam.gameObject) * ShotsPerSecond(handler, beam) : 0f);
        _burstRadius = prefab == null ? 0f : PrefabReferences.Reachable(prefab).SelectMany(part => part.GetComponentsInChildren<ExplosionHandler>(true))
            .Where(burst => (burst._damageLayerMask & (1 << UnitSides.PlayerLayer)) != 0)
            .Select(burst => burst._explosionRadius).DefaultIfEmpty(0f).Max();
        Range = new WeaponRange(Stats.Damage, Stats.Reach, projectile == null ? 0f : projectile.Spread);
        if (prefab != null && prefab.TryGetComponent<HitscanProjectileHandler>(out var hitscan))
            Range = Range with { FallOffStart = hitscan._fallOffStart, FallOffLength = hitscan._fallOffDistance, FallOff = hitscan._fallOffAmount };
    }

    /// <summary>The weapon's handler.</summary>
    public PlayerWeaponHandler Handler { get; }

    /// <summary>How far the weapon reaches and how much damage it deals.</summary>
    public AiWeapon Stats { get; }

    /// <summary>What the weapon does over distance (Common's <see cref="WeaponRange" />).</summary>
    public WeaponRange Range { get; }

    /// <summary>True if what the weapon fires bursts with damage to the side that fires it too, as a Bombard's rockets do.</summary>
    public bool BurstHurtsOwnSide => _burstRadius > 0f;

    /// <summary>
    ///     Where a shot set to go off as far away as <paramref name="aim" /> hurts the side that fires it, with the weapon pointing
    ///     the way <paramref name="way" />, or for null as it does; null for a weapon whose shots don't. Such shots fly over
    ///     whatever is on their way.
    /// </summary>
    public BurstArea? OwnBurst(Vector2 aim, Vector2? way = null)
    {
        if (!BurstHurtsOwnSide || _ranged == null)
            return null;
        var from = (Vector2)_muzzle.position;
        var range = _ranged.DynamicRange;
        return BurstArea.Of(AiSquads.Numeric(from), AiSquads.Numeric(way ?? _muzzle.right), (aim - from).magnitude,
            new BurstFuse(range._minRange, range._maxRange, range._distanceSpread), _ranged.EnableDynamicSpread ? _ranged.DynamicAccuracy.CurrentSpread : _ranged.Spread,
            _burstRadius, FlightTime);
    }

    /// <summary>The shots the weapon fired.</summary>
    public int Shots { get; set; }

    /// <summary>True while the weapon is there to fire; false once it is destroyed or switched off.</summary>
    public bool IsActive => Handler != null && Handler.isActiveAndEnabled;

    /// <summary>True while the weapon has a round to fire.</summary>
    public bool IsLoaded => !Handler.IsReloading();

    /// <summary>True for a weapon a turret carries,false for one fixed to the hull.</summary>
    public bool IsTurreted => _turrets.Count > 0;

    /// <summary>
    ///     True if <paramref name="turret" /> carries the weapon; <paramref name="own" /> tells whether on itself or on another
    ///     turret mounted on it.
    /// </summary>
    public bool IsOn(TurretHandler turret, out bool own)
    {
        var at = _turrets.IndexOf(turret);
        own = at == 0;
        return at >= 0;
    }

    /// <summary>How far <paramref name="aim" /> is off the way the weapon points, in degrees counter-clockwise.</summary>
    public float Off(Vector2 aim) => Vector2.SignedAngle(Handler.transform.right, aim - (Vector2)Handler.transform.position);

    /// <summary>
    ///     How fast its recoil turns the hull, a <paramref name="body" /> that turns freely, in degrees a second counter-clockwise
    ///     (<see cref="KickHold.TurnRate" />), as it fires from a full magazine for as long as it would hold its fire.
    /// </summary>
    public float Kick(Rigidbody2D body)
    {
        if (_recoil == null)
            return 0f;
        var at = _recoil.transform;
        var force = _recoil._recoilForce * (_recoil._recoilModifierSet ? _recoil._recoilModifier : 1f);
        return KickHold.TurnRate(AiSquads.Numeric((Vector2)at.position - body.worldCenterOfMass), AiSquads.Numeric(-(Vector2)at.right * force), _kicksPerSecond, body.inertia,
            body.angularDamping);
    }

    /// <summary>
    ///     How fast the turrets that carry both this weapon and <paramref name="other" /> bring them round, in degrees a second;
    ///     null when none does, or when they don't turn all the way round.
    /// </summary>
    public float? TurnsWith(MountedWeapon other)
    {
        float? speed = null;
        foreach (var turret in _turrets)
            if (turret != null && turret._angleLimitLeft + turret._angleLimitRight >= 360 && other._turrets.Contains(turret))
                speed = Mathf.Max(speed ?? 0f, turret.RotationSpeed);
        return speed;
    }

    /// <summary>True while the weapon, able to fire at <paramref name="time" />, holds for those its recoil keeps from bearing, which deal <paramref name="waiting" /> together.</summary>
    public bool HoldsFor(float waiting, float time) => _hold.Holds(waiting, Stats.Damage, time);

    /// <summary>How the weapon stands to <paramref name="target" /> when it is aimed at <paramref name="aim" />, on a vehicle whose body is <paramref name="body" />.</summary>
    public WeaponBearing BearingOn(Collider2D target, Vector2 aim, Rigidbody2D body)
    {
        var turrets = _turrets.Where(turret => turret != null).Select(turret =>
            $"{turret.name} {Mathf.DeltaAngle(0f, turret.transform.localEulerAngles.z):0} (+{turret._angleLimitLeft}/-{turret._angleLimitRight}, {turret.RotationSpeed:0}/s)");
        return new WeaponBearing(Handler.name, Shots, Reaches(target), Off(aim), Kick(body), string.Join(" on ", turrets));
    }

    /// <summary>
    ///     How far the weapon turns <paramref name="right" />, or left, in degrees, on the turrets between it and those that
    ///     <paramref name="carry" /> it with the rest of the vehicle.
    /// </summary>
    public float TurnsBack(bool right, Func<TurretHandler, bool> carry) =>
        _turrets.Where(turret => turret != null && !carry(turret)).Sum(turret => right ? turret._angleLimitRight : turret._angleLimitLeft);

    /// <summary>
    ///     Seconds a shot takes to a target <paramref name="distance" /> away; 0 for one that is there at once or steers itself.
    /// </summary>
    public float FlightTime(float distance) => _flight?.Seconds(distance) ?? 0f;

    /// <summary>True for a weapon whose shots take time to a target and don't steer.</summary>
    public bool Flies => _flight != null;

    /// <summary>
    ///     Has shots that go off at a distance set as they are fired (<see cref="DynamicWeaponRange" />) go off as far away as
    ///     <paramref name="aim" />, or for null as the vehicle's pointer.
    /// </summary>
    public void GoOffAt(Transform? aim)
    {
        if (_ranged == null)
            return;
        if (_pointer == null)
            _pointer = _ranged._gameData;
        _ranged._targetPoint = aim;
        _ranged._gameData = aim == null ? _pointer : null;
    }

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
        var flight = Flight.Of(projectile)?.Distance ?? float.PositiveInfinity;
        return projectile.TryGetComponent<GrenadeProjectileHandler>(out var grenade) && grenade._hasMaxDistance ? Mathf.Min(flight, grenade._maxDistance) : flight;
    }

    // How a projectile that flies does so (ProjectileFlight).
    private readonly record struct Flight(float Speed, float Deceleration, float Life, float Coast)
    {
        public float Distance => ProjectileFlight.Distance(Speed, Deceleration, Life, Coast);

        public float Seconds(float distance) => ProjectileFlight.Seconds(Speed, Deceleration, Life, distance, Coast);

        // Null for a projectile of another kind, such as a hitscan round.
        public static Flight? Of(GameObject projectile)
        {
            if (projectile.TryGetComponent<GrenadeProjectileHandler>(out var grenade))
                return new Flight(grenade._speed, grenade._deceleration, grenade._maxLifeSpan, 0f);
            if (projectile.TryGetComponent<PlasmaProjectileHandler>(out var plasma))
                return new Flight(plasma._speed, plasma._dissipation ? plasma._deceleration : 0f, plasma._maxLifeSpan, plasma._dissipationDelay);
            if (projectile.TryGetComponent<BasicProjectileHandler>(out var basic))
                return new Flight(basic._speed, 0f, basic._maxLifeSpan, 0f);
            return null;
        }
    }

    // How often a shot's recoil acts: once for every projectile of a salvo, or once for all of them.
    private static float Kicks(ProjectileWeaponHandler weapon) => weapon._applyRecoilOnce ? 1f : weapon._salvoCount;

    // A plasma bolt's dissipation is damage it loses, not deals.
    private static float Damage(GameObject? fired) =>
        fired == null || !DamageScale.IsAvailable
            ? 0f
            : PrefabReferences.Reachable(fired).SelectMany(DamageDealer.Below).Where(dealer => dealer.Kind != nameof(PlasmaProjectileHandler)).Sum(dealer => dealer.Damage);

    private static float ShotsPerSecond(PlayerWeaponHandler handler, ProjectileWeaponHandler weapon, float within = float.PositiveInfinity)
    {
        var roundsPerShot = WeaponRounds.TakesOnePerProjectile(weapon) ? Math.Max(1, weapon._salvoCount) : 1;
        return MagazineCycle.ShotsPerSecond(handler.MaxAmmo, roundsPerShot, weapon.ShotIntervalSeconds, handler.GetReloadTime(), within);
    }

    private static float ShotsPerSecond(PlayerWeaponHandler handler, BeamWeaponHandler beam, float within = float.PositiveInfinity) =>
        MagazineCycle.ShotsPerSecond(handler.MaxAmmo, 1, beam.Firerate, handler.GetReloadTime(), within);
}
