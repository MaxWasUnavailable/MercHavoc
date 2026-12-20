using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Weapons;
using MercHavoc.Core.Items;
using MercHavoc.Core.Traits;
using UnityEngine;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     Applies weapon effects to a weapon item variant's copy and its template (<see cref="WeaponTemplates" />), whose
///     components hold the weapon's stats:
///     <list type="bullet">
///         <item>
///             reload time and magazine on <see cref="PlayerWeaponHandler" />, the item data following for the HUD; a weapon
///             that takes a round per projectile of a salvo must hold whole salvos, as it fires one out without checking
///             its magazine;
///         </item>
///         <item>
///             fire rate on <see cref="ProjectileWeaponHandler" />: every delay between shots, those within a salvo
///             included, is divided by the factor;
///         </item>
///         <item>spread on <see cref="ProjectileWeaponHandler" />: the fixed or the dynamic one, whichever the weapon uses (the game's beams have none);</item>
///         <item>recoil on <see cref="WeaponRecoilHandler" />;</item>
///         <item>
///             damage on every <see cref="DamageDealer" /> of the weapon and of the projectiles, explosions and
///             sub-munitions it spawns, which become templates of its own; rounding must leave none as it is.
///         </item>
///     </list>
///     An autoloader (<see cref="WeaponAutoloader" />) sets the weapon to recharge over time with no manual reload, which
///     the game's card, HUD and every spawned weapon follow.
/// </summary>
[Feature(ItemVariants.FeatureName)]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._maxAmmo))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._currentAmmo))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._reloadTime))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._fireRate))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._fireDelay))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._salvoBuffer))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._fireAccuracy))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._salvoCount))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.OnProjectileSpawn))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.EnableDynamicFireRate))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.DynamicFireRate))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.EnableDynamicSpread))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler.DynamicAccuracy))]
[RequiresMember(typeof(DynamicWeaponFireRate), nameof(DynamicWeaponFireRate.StartFireRate))]
[RequiresMember(typeof(DynamicWeaponFireRate), nameof(DynamicWeaponFireRate.EndFireRate))]
[RequiresMember(typeof(DynamicWeaponAccuracy), nameof(DynamicWeaponAccuracy.DefaultSpread))]
[RequiresMember(typeof(DynamicWeaponAccuracy), nameof(DynamicWeaponAccuracy.TargetSpread))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler.ConsumeAmmo))]
[RequiresMember(typeof(EquipmentItemData), nameof(EquipmentItemData.MaxAmmo))]
[RequiresMember(typeof(EquipmentItemData), nameof(EquipmentItemData.ReloadTime))]
[RequiresMember(typeof(WeaponRecoilHandler), nameof(WeaponRecoilHandler._recoilForce))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._rechargeOverTime))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._rechargeDelay))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._canReload))]
internal static class WeaponEffects
{
    /// <summary>Applies <paramref name="effects" /> to <paramref name="copy" /> and <paramref name="template" />; returns the problems found.</summary>
    /// <exception cref="InvalidOperationException">The template isn't a weapon.</exception>
    public static IEnumerable<string> Apply(EquipmentItemData copy, GameObject template, IReadOnlyList<TraitEffect> effects)
    {
        var weapon = template.GetComponent<PlayerWeaponHandler>();
        if (weapon == null)
            throw new InvalidOperationException("its prefab isn't a weapon");
        var projectiles = template.GetComponentsInChildren<ProjectileWeaponHandler>(true);
        var keptDamage = new List<DamageDealer>();
        var problems = ItemEffects.Apply(effects, (kind, factor) =>
        {
            switch (kind)
            {
                case TraitEffectKind.ReloadTime:
                    var scaled = ItemEffects.Scale(ref weapon._reloadTime, factor);
                    copy.ReloadTime = weapon._reloadTime;
                    return scaled;
                case TraitEffectKind.Magazine:
                    var rounds = weapon._maxAmmo;
                    copy.MaxAmmo = weapon._currentAmmo = weapon._maxAmmo = TraitRules.Magazine(effects, rounds);
                    return weapon._maxAmmo != rounds;
                case TraitEffectKind.FireRate:
                    return projectiles.Count(projectile => ScaleDelays(projectile, 1 / factor)) > 0;
                case TraitEffectKind.Spread:
                    return projectiles.Count(projectile => ScaleSpread(projectile, factor)) > 0;
                case TraitEffectKind.Recoil:
                    return template.GetComponentsInChildren<WeaponRecoilHandler>(true).Count(recoil => ItemEffects.Scale(ref recoil._recoilForce, factor)) > 0;
                case TraitEffectKind.Damage:
                    return ScaleDamage(template, TraitRules.Factor(effects, kind), keptDamage);
                default:
                    return false;
            }
        }).Concat(keptDamage.Select(dealer => $"damage changes nothing on {dealer.Kind} {dealer.Damage}"));
        if (effects.All(effect => effect.Kind != TraitEffectKind.Magazine))
            return problems;
        return problems.Concat(projectiles
            .Where(projectile => WeaponRounds.TakesOnePerProjectile(projectile) && weapon._maxAmmo % projectile._salvoCount != 0)
            .Select(projectile => $"a magazine of {weapon._maxAmmo} isn't a number of whole salvos of {projectile._salvoCount}"));
    }

    /// <summary>
    ///     Gives the weapon of <paramref name="template" />, its effects applied, <paramref name="autoloader" /> if any, with an
    ///     <see cref="AutoloaderFeed" /> for one with a rate; returns the problem if it can't take one
    ///     (<see cref="WeaponAutoloader.Problem" />).
    /// </summary>
    public static IEnumerable<string> Autoload(GameObject template, WeaponAutoloader? autoloader)
    {
        if (autoloader == null)
            return [];
        var weapon = template.GetComponent<PlayerWeaponHandler>();
        if (WeaponAutoloader.Problem(weapon._maxAmmo, FaultyWeapon.RoundsPerShot(template), weapon._rechargeOverTime) is { } problem)
            return [$"autoloader: {problem}"];
        weapon._rechargeOverTime = true;
        weapon._rechargeDelay = (float)autoloader.Delay;
        weapon._canReload = false;
        if (autoloader.Rate is { } rate)
            AutoloaderFeed.Add(template, rate);
        return [];
    }

    // True if that changed any damage; the rest, which rounding kept as it was, is added to kept.
    private static bool ScaleDamage(GameObject template, double factor, List<DamageDealer> kept)
    {
        if (!DamageScale.IsAvailable)
            return false;
        var dealers = WeaponTemplates.OwnProjectiles(template).Append(template).SelectMany(DamageDealer.Below).Where(dealer => dealer.Damage > 0).ToList();
        var unchanged = dealers.Where(dealer => !dealer.Scale(factor)).ToList();
        if (unchanged.Count == dealers.Count)
            return false;
        kept.AddRange(unchanged);
        return true;
    }

    private static bool ScaleDelays(ProjectileWeaponHandler projectile, float factor)
    {
        var rate = projectile.DynamicFireRate;
        return ItemEffects.Scale(ref projectile._fireRate, factor)
               | ItemEffects.Scale(ref projectile._fireDelay, factor)
               | ItemEffects.Scale(ref projectile._salvoBuffer, factor)
               | (projectile.EnableDynamicFireRate && ItemEffects.Scale(ref rate.StartFireRate, factor) | ItemEffects.Scale(ref rate.EndFireRate, factor));
    }

    private static bool ScaleSpread(ProjectileWeaponHandler projectile, float factor)
    {
        var accuracy = projectile.DynamicAccuracy;
        return projectile.EnableDynamicSpread
            ? ItemEffects.Scale(ref accuracy.DefaultSpread, factor) | ItemEffects.Scale(ref accuracy.TargetSpread, factor)
            : ItemEffects.Scale(ref projectile._fireAccuracy, factor);
    }
}
