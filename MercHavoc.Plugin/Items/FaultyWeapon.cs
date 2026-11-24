using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using UnityEngine;
using UnityEngine.Events;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     A weapon that jams or overheats (<see cref="WeaponLockout" />), as a component of its template
///     (<see cref="WeaponTemplates" />) and so of every weapon spawned from it. It counts a round where the weapon takes one
///     from its magazine: per shot, per projectile of a salvo or per damage tick of a beam. A locked weapon is out of
///     ammunition and reloading for the game, with its magazine left as it is, so it doesn't fire, recharge or take a manual
///     reload, and its group's salvo skips it.
/// </summary>
[Feature(ItemVariants.FeatureName)]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._hasAmmo))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._hasEmptyShot))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._isReloading))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._maxAmmo))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler.ConsumeAmmo))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler.OnStartReload))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler.Reload))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.OnShoot))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.OnProjectileSpawn))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._salvoCount))]
[RequiresMember(typeof(BeamWeaponHandler), nameof(BeamWeaponHandler.OnDamageTick))]
internal sealed class FaultyWeapon : MonoBehaviour
{
    // Unity copies serialized fields of simple types to the weapons spawned from the template. A jam chance or heat per
    // shot of 0 is none.
    [SerializeField]
    private double _jamChancePercent;

    [SerializeField]
    private double _jamClearSeconds;

    [SerializeField]
    private double _heatPerShot;

    [SerializeField]
    private double _coolPerSecond;

    private IWeaponHandler _handler = null!;

    /// <summary>The weapon.</summary>
    public PlayerWeaponHandler Weapon { get; private set; } = null!;

    /// <summary>Its jams and heat.</summary>
    public WeaponLockout Lockout { get; private set; } = null!;

    /// <summary>
    ///     Gives the weapon of <paramref name="template" />, its traits applied, the faults <paramref name="faults" />; returns
    ///     the problems found. Faults change nothing on a weapon whose every shot empties the magazine, since reloading ends
    ///     a lockout.
    /// </summary>
    public static IEnumerable<string> Apply(GameObject template, WeaponFaults faults)
    {
        if (faults == WeaponFaults.None)
            return [];

        var weapon = template.AddComponent<FaultyWeapon>();
        weapon._jamChancePercent = faults.Jam?.ChancePercent ?? 0;
        weapon._jamClearSeconds = faults.Jam?.ClearSeconds ?? 0;
        weapon._heatPerShot = faults.Heat?.PerShot ?? 0;
        weapon._coolPerSecond = faults.Heat?.CoolPerSecond ?? 0;

        var problems = new List<string>();
        if (RoundsPerShot(template) < template.GetComponent<PlayerWeaponHandler>()._maxAmmo)
            return problems;
        if (faults.Jam != null)
            problems.Add("jam changes nothing");
        if (faults.Heat != null)
            problems.Add("heat changes nothing");
        return problems;
    }

    /// <summary>True if the weapon takes a round per projectile of a salvo; false if it takes one per shot.</summary>
    public static bool TakesARoundPerProjectile(ProjectileWeaponHandler projectile) =>
        Enumerable.Range(0, projectile.OnProjectileSpawn.GetPersistentEventCount())
            .Any(listener => projectile.OnProjectileSpawn.GetPersistentMethodName(listener) == nameof(PlayerWeaponHandler.ConsumeAmmo));

    private static int RoundsPerShot(GameObject template) =>
        template.GetComponentsInChildren<ProjectileWeaponHandler>(true)
            .Where(TakesARoundPerProjectile).Select(projectile => projectile._salvoCount).DefaultIfEmpty(1).Max();

    private void Awake()
    {
        Lockout = new WeaponLockout(new WeaponFaults(
            _jamChancePercent > 0 ? new WeaponJam(_jamChancePercent, _jamClearSeconds) : null,
            _heatPerShot > 0 ? new WeaponHeat(_heatPerShot, _coolPerSecond) : null));
        Weapon = GetComponent<PlayerWeaponHandler>();
        _handler = GetComponent<IWeaponHandler>();
        // A runtime listener runs after the prefab's, so the round is already taken from the magazine.
        Rounds()?.AddListener(OnRound);
    }

    private UnityEvent? Rounds() => _handler switch
    {
        ProjectileWeaponHandler projectile => TakesARoundPerProjectile(projectile) ? projectile.OnProjectileSpawn : projectile.OnShoot,
        BeamWeaponHandler beam => beam.OnDamageTick,
        _ => null
    };

    private void OnRound()
    {
        var locked = Lockout.IsLocked;
        Lockout.Fire(Random.value, Weapon.IsInvoking(nameof(PlayerWeaponHandler.Reload)));
        if (Lockout.IsLocked && !locked)
            SetLocked(true);
        else if (locked && !Lockout.IsLocked)
            // The rest of a salvo emptied the magazine; the game doesn't announce the reload of a weapon that is already reloading.
            Weapon.OnStartReload?.Invoke();
    }

    private void Update()
    {
        var locked = Lockout.IsLocked;
        Lockout.Pass(Time.deltaTime, _handler.CheckFiring() && !Weapon._isReloading);
        if (locked && !Lockout.IsLocked)
            SetLocked(false);
    }

    private void SetLocked(bool locked)
    {
        Weapon._hasAmmo = !locked;
        Weapon._isReloading = locked;
        Weapon._hasEmptyShot = false;
        _handler.SetAmmo(!locked);
    }
}
