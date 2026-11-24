using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Traits;

namespace MercHavoc.Plugin.Items;

/// <summary>What applying weapon and module effects has in common.</summary>
internal static class ItemEffects
{
    /// <summary>
    ///     Applies each kind of <paramref name="effects" /> once through <paramref name="apply" />, which takes the kind's
    ///     factor and returns whether it changed anything; returns a problem for each kind that changed nothing.
    /// </summary>
    public static IEnumerable<string> Apply(IReadOnlyList<TraitEffect> effects, Func<TraitEffectKind, float, bool> apply) =>
        effects.Select(effect => effect.Kind).Distinct().ToList()
            .Where(kind => !apply(kind, (float)TraitRules.Factor(effects, kind)))
            .Select(kind => $"{kind.Name()} changes nothing")
            .ToList();

    /// <summary>Multiplies <paramref name="value" /> by <paramref name="factor" />, rounded as <see cref="StatRounding" /> does; true if that changed it.</summary>
    public static bool Scale(ref float value, float factor)
    {
        var was = value;
        value = (float)StatRounding.Round(value * factor);
        return value != was;
    }
}
