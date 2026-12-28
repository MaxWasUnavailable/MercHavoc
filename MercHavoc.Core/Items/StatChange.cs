using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Items;

/// <summary>What changed a stat, shown in brackets on the stat's row.</summary>
/// <param name="Text">The change with its sign, such as "+200%" or "-2".</param>
/// <param name="IsBetter">True if the change is for the better, false if it is for the worse.</param>
public sealed record StatChange(string Text, bool IsBetter)
{
    // The stats a player wants low.
    private static readonly HashSet<TraitEffectKind> LowerIsBetter =
        [TraitEffectKind.ReloadTime, TraitEffectKind.Spread, TraitEffectKind.Recoil, TraitEffectKind.Weight];

    /// <summary>The same change of a stat that counts the other way, such as the weight of a part that takes weight off.</summary>
    public StatChange Reversed => this with { IsBetter = !IsBetter };

    /// <summary>What the effects of <paramref name="kind" /> among <paramref name="effects" /> change together, as <see cref="TraitRules" /> adds them up; null for nothing.</summary>
    public static StatChange? Of(IReadOnlyCollection<TraitEffect> effects, TraitEffectKind kind) =>
        Of(TraitRules.Factor(effects, kind), TraitRules.Added(effects, kind), !LowerIsBetter.Contains(kind));

    /// <summary>
    ///     What the effects on a reload time among <paramref name="effects" /> and a unit that reloads
    ///     <paramref name="speed" /> times as fast change on it together; null for nothing.
    /// </summary>
    public static StatChange? OfReloadTime(IReadOnlyCollection<TraitEffect> effects, double speed) =>
        Of(TraitRules.Factor(effects, TraitEffectKind.ReloadTime) / speed, 0, false);

    /// <summary>
    ///     What the effects on a reload time among <paramref name="effects" />, and a unit that reloads
    ///     <paramref name="speed" /> times as fast, change on the rounds a second it gives: half the time is "+100%". Null for
    ///     nothing.
    /// </summary>
    public static StatChange? OfReloadRate(IReadOnlyCollection<TraitEffect> effects, double speed = 1) =>
        Of(speed / TraitRules.Factor(effects, TraitEffectKind.ReloadTime), 0, true);

    private static StatChange? Of(double factor, double added, bool higherIsBetter)
    {
        var percent = Math.Round((factor - 1) * 100, 1);
        var parts = new[] { percent == 0 ? null : $"{Signed(percent)}%", added == 0 ? null : Signed(added) }.Where(part => part != null).ToList();
        return parts.Count == 0 ? null : new StatChange(string.Join(", ", parts), (percent == 0 ? added : percent) > 0 == higherIsBetter);
    }

    private static string Signed(double amount) => amount.ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture);
}
