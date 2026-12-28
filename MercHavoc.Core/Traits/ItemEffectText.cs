using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Items;

namespace MercHavoc.Core.Traits;

/// <summary>The effects of an item, its variant's own or a trait's, for the player.</summary>
internal static class ItemEffectText
{
    /// <summary>A row per kind in kind order, each its label, the changes ("Mag Size", "+50%, +2") and the kind's card keyword.</summary>
    public static IEnumerable<StatRow> Rows(IEnumerable<TraitEffect> effects) =>
        effects.GroupBy(effect => effect.Kind).OrderBy(kind => kind.Key)
            .Select(kind => new StatRow(kind.First().Label, string.Join(", ", kind.Select(effect => effect.Change)), CardKeywords.OfKind(kind.Key), kind.Key));

    /// <summary>The effects in kind order on one line: "Mag Size +50%, Mag Size +2, Reload Time -15%".</summary>
    public static string Line(IEnumerable<TraitEffect> effects) =>
        string.Join(", ", effects.OrderBy(effect => effect.Kind).Select(effect => effect.Summary));
}
