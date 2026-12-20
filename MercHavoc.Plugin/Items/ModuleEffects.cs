using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using MercHavoc.Core.Traits;
using UnityEngine.Localization;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     Changes a module item variant's copy: first its own settings (<see cref="Set" />), the modifiers, weight and
///     uniqueness that replace its base's, then its effects (<see cref="Apply" />), strength to the amount of each of its
///     modifiers, which <c>ModifierHelperClass</c> sums over the fitted modules, and weight to its weight. Its abilities apply
///     to the vehicle it is fitted to as that spawns (<see cref="Units.UnitAbilities" />).
/// </summary>
[Feature(ItemVariants.FeatureName)]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.ModuleModifiers))]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.VehicleModifiers))]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.WeaponMountModifiers))]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.Weight))]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.Uniqueness))]
[RequiresMember(typeof(ModuleModifier), nameof(ModuleModifier.ModifierType))]
[RequiresMember(typeof(ModuleModifier), nameof(ModuleModifier.ModifierAmount))]
[RequiresMember(typeof(VehicleModifier), nameof(VehicleModifier.ModifierType))]
[RequiresMember(typeof(VehicleModifier), nameof(VehicleModifier.ModifierAmount))]
[RequiresMember(typeof(MountModifier), nameof(MountModifier.ModifierAmount))]
[RequiresMember(typeof(ItemData), nameof(ItemData.ShortDescription))]
[RequiresMember(typeof(ItemData), nameof(ItemData.Description))]
[RequiresMember(typeof(ItemData), nameof(ItemData.LongDescription))]
[RequiresMember(typeof(ItemData), nameof(ItemData.LocalizedShortDescriptionString))]
[RequiresMember(typeof(ItemData), nameof(ItemData.LocalizedDescriptionString))]
internal static class ModuleEffects
{
    private static readonly (ModuleUniqueness Uniqueness, ModuleItemData.UniquenessRule Rule)[] Rules =
    [
        (ModuleUniqueness.None, ModuleItemData.UniquenessRule.None),
        (ModuleUniqueness.PerVehicle, ModuleItemData.UniquenessRule.UniquePerVehicle),
        (ModuleUniqueness.PerMount, ModuleItemData.UniquenessRule.UniquePerGroup)
    ];

    /// <summary>
    ///     Sets <paramref name="settings" /> on <paramref name="copy" />. Its modifiers replace all three of the base's lists
    ///     and empty the descriptions, which describe the base's modifiers; returns the problems found.
    /// </summary>
    public static IEnumerable<string> Set(ModuleItemData copy, ModuleSettings settings)
    {
        var problems = new List<string>();
        if (settings.Modifiers is { } modifiers)
        {
            copy.ModuleModifiers = modifiers.Where(modifier => !modifier.IsVehicleModifier)
                .Select(modifier => new ModuleModifier
                {
                    ModifierType = Type<ModuleModifier.ModuleModifierType>(modifier.Type, problems), ModifierAmount = (float)modifier.Amount
                })
                .ToList();
            copy.VehicleModifiers = modifiers.Where(modifier => modifier.IsVehicleModifier)
                .Select(modifier => new VehicleModifier
                {
                    ModifierType = Type<VehicleModifier.VehicleModifierType>(modifier.Type, problems), ModifierAmount = (float)modifier.Amount
                })
                .ToList();
            copy.WeaponMountModifiers = [];
            copy.ShortDescription = copy.Description = copy.LongDescription = "";
            copy.LocalizedShortDescriptionString = new LocalizedString();
            copy.LocalizedDescriptionString = new LocalizedString();
        }

        if (settings.Weight is { } weight)
            copy.Weight = (float)weight;
        if (settings.Uniqueness is { } uniqueness)
            copy.Uniqueness = Rules.First(rule => rule.Uniqueness == uniqueness).Rule;
        return problems;
    }

    /// <summary>The uniqueness of the game's <paramref name="rule" />.</summary>
    public static ModuleUniqueness Uniqueness(ModuleItemData.UniquenessRule rule) => Rules.FirstOrDefault(pair => pair.Rule == rule).Uniqueness;

    /// <summary>
    ///     Applies <paramref name="effects" /> to <paramref name="copy" />, but for its abilities, which apply to a vehicle as it
    ///     spawns (<see cref="ModuleAbilities" />); returns the problems found.
    /// </summary>
    public static IEnumerable<string> Apply(ModuleItemData copy, IReadOnlyList<TraitEffect> effects) =>
        ItemEffects.Apply(effects.Where(effect => !ModuleAbilities.Kinds.Contains(effect.Kind)).ToList(), (kind, factor) => kind switch
        {
            TraitEffectKind.Strength => (copy.ModuleModifiers ?? []).Count(modifier => ItemEffects.Scale(ref modifier.ModifierAmount, factor))
                + (copy.VehicleModifiers ?? []).Count(modifier => ItemEffects.Scale(ref modifier.ModifierAmount, factor))
                + (copy.WeaponMountModifiers ?? []).Count(modifier => ItemEffects.Scale(ref modifier.ModifierAmount, factor)) > 0,
            TraitEffectKind.Weight => ItemEffects.Scale(ref copy.Weight, factor),
            _ => false
        });

    // The game's modifier type named type; a problem if the game has none of that name.
    private static T Type<T>(string type, List<string> problems) where T : struct, Enum
    {
        if (Enum.TryParse(type, out T parsed))
            return parsed;
        problems.Add($"the game has no modifier type '{type}'");
        return default;
    }
}
