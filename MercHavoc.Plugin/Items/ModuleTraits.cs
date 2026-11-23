using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Traits;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     Applies module trait effects to a module item variant's copy: strength to the amount of each of its modifiers, which
///     <c>ModifierHelperClass</c> sums over the fitted modules, and weight to its weight.
/// </summary>
[Feature(ItemVariants.FeatureName)]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.ModuleModifiers))]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.VehicleModifiers))]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.WeaponMountModifiers))]
[RequiresMember(typeof(ModuleItemData), nameof(ModuleItemData.Weight))]
internal static class ModuleTraits
{
    /// <summary>Applies <paramref name="traits" /> to <paramref name="copy" />; returns the effect kinds that changed nothing.</summary>
    public static IEnumerable<TraitEffectKind> Apply(ModuleItemData copy, IReadOnlyList<Trait> traits) =>
        ItemTraits.Unchanged(traits, (kind, factor) => kind switch
        {
            TraitEffectKind.Strength => (copy.ModuleModifiers ?? []).Count(modifier => ItemTraits.Scale(ref modifier.ModifierAmount, factor))
                + (copy.VehicleModifiers ?? []).Count(modifier => ItemTraits.Scale(ref modifier.ModifierAmount, factor))
                + (copy.WeaponMountModifiers ?? []).Count(modifier => ItemTraits.Scale(ref modifier.ModifierAmount, factor)) > 0,
            TraitEffectKind.Weight => ItemTraits.Scale(ref copy.Weight, factor),
            _ => false
        });
}
