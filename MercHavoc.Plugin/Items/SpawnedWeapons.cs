using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Combat;
using ManagerData;
using MercHavoc.Allies;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Items;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     <c>dump-state</c>'s <c>weapons</c>: the weapons of the player's unit and of every AI vehicle as spawned, by weapon
///     mount, each with its item's identifier, magazine, reload time (and recharge delay of one that recharges, and the top-up rate of one with an <see cref="AutoloaderFeed" />), shots per second, spread, recoil and the damage
///     of the weapon and of every prefab it spawns, and for a <see cref="FaultyWeapon" /> its rounds, jams and overheatings
///     so far, its heat and whether it is locked. After its weapons, an AI vehicle's own
///     projectile templates are listed: an enemy-side vehicle's flipped and scaled ones, a squadmate's
///     <see cref="AiVehicle.PointerTemplates" />.
/// </summary>
[RequiresMember(typeof(P_WeaponSpawner), nameof(P_WeaponSpawner._weaponMountId))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._currentAmmo))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._rechargeDelay))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._reloadTime))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.GetRoF))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.EnableDynamicSpread))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.DynamicAccuracy))]
[RequiresMember(typeof(DynamicWeaponAccuracy), nameof(DynamicWeaponAccuracy.DefaultSpread))]
[RequiresMember(typeof(DynamicWeaponAccuracy), nameof(DynamicWeaponAccuracy.TargetSpread))]
[RequiresMember(typeof(WeaponRecoilHandler), nameof(WeaponRecoilHandler._recoilForce))]
internal static class SpawnedWeapons
{
    internal static void Initialize()
    {
        if (Features.IsEnabled(typeof(SpawnedWeapons)))
            DebugState.Register("weapons", Describe);
    }

    private static string Describe()
    {
        var vehicles = new List<string>();
        var player = Object.FindAnyObjectByType<PlayerHealthHandler>();
        var loadout = AiVehicles.PlayerLoadout;
        if (player != null && loadout != null)
            vehicles.Add($"player [{Describe(player.gameObject, loadout)}]");
        vehicles.AddRange(AiVehicles.All.Select(vehicle => $"{vehicle.name} [{Describe(vehicle.gameObject, vehicle.Loadout)}]{Templates(vehicle)}"));
        return vehicles.Count == 0 ? "none" : string.Join("; ", vehicles);
    }

    // "0: item:ac20-long | AC-20 Long Barrel 3/3 | reload 10 s | 1.2/s | spread 4 | recoil 12 | damage ProjectileHitHandler 35".
    private static string Describe(GameObject vehicle, PlayerLoadoutData loadout) =>
        string.Join(", ", vehicle.GetComponentsInChildren<P_WeaponSpawner>(true)
            .OrderBy(mount => mount._weaponMountId)
            .Select(mount => (Id: mount._weaponMountId, Weapon: mount.GetComponentInChildren<PlayerWeaponHandler>(true)))
            .Where(mount => mount.Weapon != null)
            .Select(mount => $"{mount.Id}: {Item(loadout, mount.Id)} {Describe(mount.Weapon)}"));

    private static string Item(PlayerLoadoutData loadout, int mount)
    {
        var item = mount >= loadout.SelectedWeaponItems.Length ? null : loadout.SelectedWeaponItems[mount];
        return item == null ? "?" : $"{item.UnlockGuid} | {item.ItemName}";
    }

    private static string Describe(PlayerWeaponHandler weapon)
    {
        var projectile = weapon.GetComponentInChildren<ProjectileWeaponHandler>(true);
        var beam = weapon.GetComponentInChildren<BeamWeaponHandler>(true);
        var recoil = weapon.GetComponentsInChildren<WeaponRecoilHandler>(true).Select(handler => Number(handler._recoilForce));
        var shots = projectile != null ? projectile.GetRoF(weapon.MaxAmmo) : beam != null ? $"{Number(1 / beam.Firerate)}/s" : "?";
        var spread = projectile == null ? "none"
            : projectile.EnableDynamicSpread ? $"{Number(projectile.DynamicAccuracy.DefaultSpread)}-{Number(projectile.DynamicAccuracy.TargetSpread)}"
            : Number(projectile.Spread);
        var recharge = weapon.CanRecharge ? $", recharges after {Number(weapon._rechargeDelay)} s{TopUp(weapon)}" : "";
        return $"{weapon._currentAmmo}/{weapon.MaxAmmo} | reload {Number(weapon.GetReloadTime())} s{recharge} | {shots} | spread {spread} | recoil {string.Join("+", recoil.DefaultIfEmpty("none"))}{Damage(PrefabReferences.Reachable(weapon.gameObject))}{Faults(weapon)}";
    }

    // " templates [20MM | damage ProjectileHitHandler 4.2 + ExplosionHandler 1]".
    private static string Templates(AiVehicle vehicle)
    {
        var templates = new[] { vehicle.Templates, vehicle.PointerTemplates }.Where(holder => holder != null).SelectMany(holder => holder!.Cast<Transform>())
            .Select(template => template.name + Damage(PrefabReferences.Reachable(template.gameObject)))
            .ToList();
        return templates.Count == 0 ? "" : $" templates [{string.Join(", ", templates)}]";
    }

    // " | damage ProjectileHitHandler 35 + ExplosionHandler 5".
    private static string Damage(IEnumerable<GameObject> roots)
    {
        var dealers = DamageScale.IsAvailable ? roots.SelectMany(DamageDealer.Below).ToList() : [];
        return dealers.Count == 0 ? "" : $" | damage {string.Join(" + ", dealers.Select(dealer => $"{dealer.Kind} {Number(dealer.Damage)}"))}";
    }

    // " at 3/s": the top-up rate of a weapon with an autoloader feed, the vehicle's reload speed included.
    private static string TopUp(PlayerWeaponHandler weapon) =>
        weapon.TryGetComponent<AutoloaderFeed>(out var feed) ? $" at {Number(weapon._maxAmmo / feed.TopUpTime(weapon) * (weapon._reloadTime / weapon.GetReloadTime()))}/s" : "";

    // " | rounds 212, jams 4, overheated 0, shown 25%, locked".
    private static string Faults(PlayerWeaponHandler weapon)
    {
        var faulty = weapon.GetComponent<FaultyWeapon>();
        if (faulty == null || faulty.Lockout is not { } lockout)
            return "";
        return $" | rounds {lockout.Rounds}, jams {lockout.Jams}, overheated {lockout.Overheats}, shown {lockout.Shown * 100:0}%{(lockout.IsLocked ? ", locked" : "")}";
    }

    private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
