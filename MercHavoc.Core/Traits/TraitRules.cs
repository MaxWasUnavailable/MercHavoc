using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Traits;

/// <summary>
///     How a unit's traits combine. The percentages of one kind (and one stat) add up, and the result scales the value
///     it changes, never below <see cref="MinFactor" /> of it; a chassis stat's added amounts are added after scaling.
/// </summary>
public static class TraitRules
{
    /// <summary>The smallest share of a value that traits leave of it.</summary>
    public const double MinFactor = 0.1;

    /// <summary>The largest share of a hit on a weapon section that traits let pass through to the hull.</summary>
    public const double MaxPassThrough = 0.9;

    /// <summary>The effects of <paramref name="traits" /> of kind <paramref name="kind" />, in trait order.</summary>
    public static IEnumerable<TraitEffect> Effects(IEnumerable<Trait> traits, TraitEffectKind kind) =>
        traits.SelectMany(trait => trait.Effects).Where(effect => effect.Kind == kind);

    /// <summary>
    ///     What <paramref name="traits" /> scale a value changed by percentage effects of <paramref name="kind" /> by
    ///     (of <paramref name="stat" /> for chassis stat effects): 1 without such effects.
    /// </summary>
    public static double Factor(IEnumerable<Trait> traits, TraitEffectKind kind, ChassisStat? stat = null)
    {
        var percent = Effects(traits, kind).Where(effect => !effect.Added && (kind != TraitEffectKind.ChassisStat || effect.Stat == stat)).Sum(effect => effect.Amount);
        return Math.Max(MinFactor, 1 + percent / 100);
    }

    /// <summary>What the chassis stat effects of <paramref name="traits" /> that add an amount add to <paramref name="stat" />, after scaling.</summary>
    public static double Added(IEnumerable<Trait> traits, ChassisStat stat) =>
        Effects(traits, TraitEffectKind.ChassisStat).Where(effect => effect.Added && effect.Stat == stat).Sum(effect => effect.Amount);

    /// <summary>
    ///     The share of a hit on a weapon section that passes through to the hull, from the section's own
    ///     <paramref name="share" /> and the section pass-through effects of <paramref name="traits" />; a changed share
    ///     is at most <see cref="MaxPassThrough" />.
    /// </summary>
    public static double PassThrough(IEnumerable<Trait> traits, double share)
    {
        var factor = Factor(traits, TraitEffectKind.SectionPassThrough);
        return factor == 1 ? share : Math.Min(MaxPassThrough, share * factor);
    }
}
