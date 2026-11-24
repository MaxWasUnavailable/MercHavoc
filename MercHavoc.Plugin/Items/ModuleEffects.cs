using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Traits;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     Applies module effects to a module item variant's copy: strength to the amount of each of its modifiers, which
///     <c>ModifierHelperClass</c> sums over the fitted modules, and weight to its weight.
/// </summary>
[Feature(ItemVariants.FeatureName)]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.ModuleModifiers))]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.VehicleModifiers))]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.WeaponMountModifiers))]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.Weight))]
[RequiresMember(typeof(ModuleModifier), nameof(ModuleModifier.ModifierAmount))]
[RequiresMember(typeof(VehicleModifier), nameof(VehicleModifier.ModifierAmount))]
[RequiresMember(typeof(MountModifier), nameof(MountModifier.ModifierAmount))]
internal static class ModuleEffects
{
    /// <summary>Applies <paramref name="effects" /> to <paramref name="copy" />; returns the problems found.</summary>
    public static IEnumerable<string> Apply(ModuleItemData copy, IReadOnlyList<TraitEffect> effects) =>
        ItemEffects.Apply(effects, (kind, factor) => kind switch
        {
            TraitEffectKind.Strength => (copy.ModuleModifiers ?? []).Count(modifier => ItemEffects.Scale(ref modifier.ModifierAmount, factor))
                + (copy.VehicleModifiers ?? []).Count(modifier => ItemEffects.Scale(ref modifier.ModifierAmount, factor))
                + (copy.WeaponMountModifiers ?? []).Count(modifier => ItemEffects.Scale(ref modifier.ModifierAmount, factor)) > 0,
            TraitEffectKind.Weight => ItemEffects.Scale(ref copy.Weight, factor),
            _ => false
        });
}
