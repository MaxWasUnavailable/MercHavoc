using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Traits;

namespace MercHavoc.Plugin.Items;

/// <summary>What applying weapon and module traits has in common.</summary>
internal static class ItemTraits
{
    /// <summary>
    ///     Applies each effect kind of <paramref name="traits" /> once through <paramref name="apply" />, which takes the kind's
    ///     factor and returns whether it changed anything; returns a problem for each kind that changed nothing.
    /// </summary>
    public static IEnumerable<string> Apply(IReadOnlyList<Trait> traits, Func<TraitEffectKind, float, bool> apply) =>
        traits.SelectMany(trait => trait.Effects).Select(effect => effect.Kind).Distinct().ToList()
            .Where(kind => !apply(kind, (float)TraitRules.Factor(traits, kind)))
            .Select(kind => $"{kind.Name()} changes nothing")
            .ToList();

    /// <summary>Multiplies <paramref name="value" /> by <paramref name="factor" />; true if that changed it.</summary>
    public static bool Scale(ref float value, float factor)
    {
        var was = value;
        value *= factor;
        return value != was;
    }
}
