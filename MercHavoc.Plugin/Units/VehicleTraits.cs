using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Traits;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Applies the trait effects on vehicle data to a unit's own copy of its chassis's <see cref="VehicleItemData" />
///     (<see cref="UnitVehicles" />), never to the shared chassis:
///     <list type="bullet">
///         <item>
///             chassis stats scale or add to <see cref="VehicleItemData.MaxHealth" />, <see cref="VehicleItemData.MaxArmor" />,
///             <see cref="VehicleItemData.MaxShield" /> and their regeneration, from which <c>ModifierHelperClass</c>
///             sizes the vehicle's health (<c>PlayerHealthHandler</c> for the player, <c>AiVehicle</c> for a squadmate);
///         </item>
///         <item>
///             vehicle modifiers are added to <see cref="VehicleItemData.VehicleModifiers" />, which
///             <c>ModifierHelperClass</c> sums for the reload and radar range of the selected vehicle;
///         </item>
///         <item>
///             mount modifiers are added to the weapon mounts' <see cref="EquipmentMount.Modifiers" />, which
///             <c>P_WeaponSpawner.LoadWeapon</c> applies to the weapon on the mount. Reload speed amounts add up there;
///             the game applies one recoil modifier per mount, so a trait's recoil modifier multiplies the mount's own.
///         </item>
///     </list>
///     An effect that can't be applied is logged and left out; the others still apply.
/// </summary>
internal static class VehicleTraits
{
    private static readonly ChassisStat[] Stats = (ChassisStat[])Enum.GetValues(typeof(ChassisStat));

    /// <summary>Applies <paramref name="traits" /> to <paramref name="copy" />, a unit's own copy of its chassis's data.</summary>
    public static void Apply(VehicleItemData copy, IReadOnlyList<Trait> traits, ILogger logger)
    {
        foreach (var stat in Stats.Where(stat => TraitRules.Effects(traits, TraitEffectKind.ChassisStat).Any(effect => effect.Stat == stat)))
        {
            var factor = (float)TraitRules.Factor(traits, TraitEffectKind.ChassisStat, stat);
            var added = (float)TraitRules.Added(traits, TraitEffectKind.ChassisStat, stat);
            Try(copy, $"{stat} {factor:0.###}x {added:+0.#;-0.#;+0}", logger, () => Change(copy, stat, factor, added));
        }

        foreach (var trait in traits)
        foreach (var effect in trait.Effects)
            switch (effect.Kind)
            {
                case TraitEffectKind.VehicleModifier:
                    Try(copy, $"trait '{trait.Id}': {effect.Summary}", logger, () => AddVehicleModifier(copy, effect));
                    break;
                case TraitEffectKind.MountModifier:
                    Try(copy, $"trait '{trait.Id}': {effect.Summary}", logger, () => AddMountModifier(copy, effect));
                    break;
            }
    }

    private static void Try(VehicleItemData copy, string what, ILogger logger, Action apply)
    {
        try
        {
            apply();
        }
        catch (Exception e)
        {
            logger.Error($"{copy.ItemName}: could not apply {what}; it is left out", e);
        }
    }

    // The stat scaled by factor with added added, never below 0 (health never below 1).
    private static void Change(VehicleItemData copy, ChassisStat stat, float factor, float added)
    {
        float Changed(float value) => Mathf.Max(0f, value * factor + added);
        switch (stat)
        {
            case ChassisStat.Health:
                copy.MaxHealth = Mathf.Max(1, Mathf.RoundToInt(Changed(copy.MaxHealth)));
                break;
            case ChassisStat.Armor:
                copy.MaxArmor = Changed(copy.MaxArmor);
                break;
            case ChassisStat.Shield:
                copy.MaxShield = Changed(copy.MaxShield);
                break;
            case ChassisStat.HealthRegeneration:
                copy.HealthRegeneration = Changed(copy.HealthRegeneration);
                break;
            case ChassisStat.ArmorRegeneration:
                copy.ArmorRegeneration = Changed(copy.ArmorRegeneration);
                break;
            case ChassisStat.ShieldRegeneration:
                copy.ShieldRegeneration = Changed(copy.ShieldRegeneration);
                break;
        }
    }

    private static void AddVehicleModifier(VehicleItemData copy, TraitEffect effect)
    {
        var type = (VehicleModifier.VehicleModifierType)Enum.Parse(typeof(VehicleModifier.VehicleModifierType), effect.Modifier!, true);
        copy.VehicleModifiers = (copy.VehicleModifiers ?? [])
            .Select(modifier => new VehicleModifier { ModifierType = modifier.ModifierType, ModifierAmount = modifier.ModifierAmount })
            .Append(new VehicleModifier { ModifierType = type, ModifierAmount = (float)effect.Amount })
            .ToList();
    }

    private static void AddMountModifier(VehicleItemData copy, TraitEffect effect)
    {
        var type = (MountModifier.MountModifierType)Enum.Parse(typeof(MountModifier.MountModifierType), effect.Modifier!, true);
        var mounts = copy.WeaponMounts ?? [];
        var targets = (effect.Mounts ?? Enumerable.Range(0, mounts.Count)).ToList();
        var missing = targets.Where(index => index < 0 || index >= mounts.Count).ToList();
        if (missing.Count > 0)
            throw new ArgumentOutOfRangeException(nameof(effect), $"the chassis has no weapon mount {string.Join(", ", missing)}");
        foreach (var index in targets)
        {
            var mount = mounts[index];
            var modifiers = (mount.Modifiers ?? []).Select(m => new MountModifier { ModifierType = m.ModifierType, ModifierAmount = m.ModifierAmount }).ToList();
            var recoil = type == MountModifier.MountModifierType.RecoilModifier ? modifiers.FirstOrDefault(m => m.ModifierType == type) : null;
            if (recoil != null)
                recoil.ModifierAmount *= (float)effect.Amount;
            else
                modifiers.Add(new MountModifier { ModifierType = type, ModifierAmount = (float)effect.Amount });
            mounts[index] = new EquipmentMount
            {
                AllowedSizes = mount.AllowedSizes?.ToList() ?? [],
                AllowedTypes = mount.AllowedTypes?.ToList() ?? [],
                Modifiers = modifiers,
                PreviewPosition = mount.PreviewPosition
            };
        }
    }
}
