using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using MercHavoc.Core.Traits;
using UnityEngine;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     Applies weapon trait effects to a weapon item variant's copy and its template (<see cref="WeaponTemplates" />), whose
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
///             sub-munitions it spawns, which become templates of its own; rounding must leave none as it is;
///         </item>
///         <item>jams and overheating with a <see cref="FaultyWeapon" />, unless every shot empties the magazine, since reloading ends a lockout.</item>
///     </list>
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
internal static class WeaponTraits
{
    /// <summary>Applies <paramref name="traits" /> to <paramref name="copy" /> and <paramref name="template" />; returns the problems found.</summary>
    /// <exception cref="InvalidOperationException">The template isn't a weapon.</exception>
    public static IEnumerable<string> Apply(EquipmentItemData copy, GameObject template, IReadOnlyList<Trait> traits)
    {
        var weapon = template.GetComponent<PlayerWeaponHandler>();
        if (weapon == null)
            throw new InvalidOperationException("its prefab isn't a weapon");
        var projectiles = template.GetComponentsInChildren<ProjectileWeaponHandler>(true);
        var faulty = RoundsPerShot(projectiles) < TraitRules.Magazine(traits, weapon._maxAmmo);
        var keptDamage = new List<DamageDealer>();
        var problems = ItemTraits.Apply(traits, (kind, factor) =>
        {
            switch (kind)
            {
                case TraitEffectKind.ReloadTime:
                    var reload = weapon._reloadTime;
                    copy.ReloadTime = weapon._reloadTime = reload * factor;
                    return weapon._reloadTime != reload;
                case TraitEffectKind.Magazine:
                    var rounds = weapon._maxAmmo;
                    copy.MaxAmmo = weapon._currentAmmo = weapon._maxAmmo = TraitRules.Magazine(traits, rounds);
                    return weapon._maxAmmo != rounds;
                case TraitEffectKind.FireRate:
                    return projectiles.Count(projectile => ScaleDelays(projectile, 1 / factor)) > 0;
                case TraitEffectKind.Spread:
                    return projectiles.Count(projectile => ScaleSpread(projectile, factor)) > 0;
                case TraitEffectKind.Recoil:
                    return template.GetComponentsInChildren<WeaponRecoilHandler>(true).Count(recoil => ItemTraits.Scale(ref recoil._recoilForce, factor)) > 0;
                case TraitEffectKind.Damage:
                    return ScaleDamage(template, TraitRules.Factor(traits, kind), keptDamage);
                case TraitEffectKind.Jam:
                case TraitEffectKind.Overheat:
                    return faulty;
                default:
                    return false;
            }
        }).Concat(keptDamage.Select(dealer => $"damage changes nothing on a {dealer.Kind} of {dealer.Damage}"));
        var faults = WeaponFaults.Of(traits);
        if (faults.JamChance > 0 || faults.CanOverheat)
            FaultyWeapon.Add(template, faults);
        if (!TraitRules.Effects(traits, TraitEffectKind.Magazine).Any())
            return problems;
        return problems.Concat(projectiles
            .Where(projectile => FaultyWeapon.TakesARoundPerProjectile(projectile) && weapon._maxAmmo % projectile._salvoCount != 0)
            .Select(projectile => $"a magazine of {weapon._maxAmmo} isn't a number of whole salvos of {projectile._salvoCount}"));
    }

    private static int RoundsPerShot(IEnumerable<ProjectileWeaponHandler> projectiles) =>
        projectiles.Where(FaultyWeapon.TakesARoundPerProjectile).Select(projectile => projectile._salvoCount).DefaultIfEmpty(1).Max();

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
        return ItemTraits.Scale(ref projectile._fireRate, factor)
               | ItemTraits.Scale(ref projectile._fireDelay, factor)
               | ItemTraits.Scale(ref projectile._salvoBuffer, factor)
               | (projectile.EnableDynamicFireRate && ItemTraits.Scale(ref rate.StartFireRate, factor) | ItemTraits.Scale(ref rate.EndFireRate, factor));
    }

    private static bool ScaleSpread(ProjectileWeaponHandler projectile, float factor)
    {
        var accuracy = projectile.DynamicAccuracy;
        return projectile.EnableDynamicSpread
            ? ItemTraits.Scale(ref accuracy.DefaultSpread, factor) | ItemTraits.Scale(ref accuracy.TargetSpread, factor)
            : ItemTraits.Scale(ref projectile._fireAccuracy, factor);
    }
}
