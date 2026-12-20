using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Items;

namespace MercHavoc.Core.Traits;

/// <summary>The effects of an item, its variant's own or a trait's, for the player.</summary>
internal static class ItemEffectText
{
    /// <summary>A row per kind in kind order, each a capitalised label, the changes ("Magazine", "+50%, +2") and the kind's card keyword.</summary>
    public static IEnumerable<StatRow> Rows(IEnumerable<TraitEffect> effects) =>
        effects.GroupBy(effect => effect.Kind).OrderBy(kind => kind.Key)
            .Select(kind => new StatRow(Capitalised(kind.First().Label), string.Join(", ", kind.Select(effect => effect.Change)), CardKeywords.OfKind(kind.Key)));

    /// <summary>The effects in kind order on one line: "Magazine +50%, magazine +2, reload time -15%".</summary>
    public static string Line(IEnumerable<TraitEffect> effects) =>
        Capitalised(string.Join(", ", effects.OrderBy(effect => effect.Kind).Select(effect => effect.Summary)));

    private static string Capitalised(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);
}
