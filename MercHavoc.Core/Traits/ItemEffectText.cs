using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Traits;

/// <summary>The effects of an item, its variant's own or a trait's, for the player.</summary>
internal static class ItemEffectText
{
    /// <summary>A row per kind in kind order, each a capitalised label and the changes: ("Magazine", "+50%, +2").</summary>
    public static IEnumerable<(string Name, string Value)> Rows(IEnumerable<TraitEffect> effects) =>
        effects.GroupBy(effect => effect.Kind).OrderBy(kind => kind.Key)
            .Select(kind => (Capitalised(kind.First().Label), string.Join(", ", kind.Select(effect => effect.Change))));

    /// <summary>The effects in kind order on one line: "Magazine +50%, magazine +2, reload time -15%".</summary>
    public static string Line(IEnumerable<TraitEffect> effects) =>
        Capitalised(string.Join(", ", effects.OrderBy(effect => effect.Kind).Select(effect => effect.Summary)));

    private static string Capitalised(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);
}
