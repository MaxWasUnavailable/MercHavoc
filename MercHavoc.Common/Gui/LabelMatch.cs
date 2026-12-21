using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MercHavoc.Common.Gui;

/// <summary>How the debug channel finds a control by its label: the labels equal to the query, else those starting with it, ignoring case.</summary>
public static class LabelMatch
{
    /// <summary>The indices of the labels equal to <paramref name="query" />, or, when none is, of those starting with it.</summary>
    public static IReadOnlyList<int> Find(IReadOnlyList<string> labels, string query)
    {
        var exact = Indices(labels, label => Matches(label, query, true));
        return exact.Count > 0 ? exact : Indices(labels, label => Matches(label, query, false));
    }

    /// <summary>
    ///     The label and the index among its matches that <paramref name="words" /> name: all the words when a label equals or
    ///     starts with them, else the words before a trailing number, with that number as the index (0 without one).
    /// </summary>
    public static (string Label, int Nth) Name(IReadOnlyList<string> labels, IReadOnlyList<string> words)
    {
        var all = string.Join(" ", words);
        if (words.Count < 2 || !int.TryParse(words[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var nth) || Find(labels, all).Count > 0)
            return (all, 0);
        return (string.Join(" ", words.Take(words.Count - 1)), nth);
    }

    /// <summary>True when <paramref name="label" /> equals <paramref name="query" /> or, unless <paramref name="exact" />, starts with it.</summary>
    public static bool Matches(string label, string query, bool exact) => exact
        ? string.Equals(label, query, StringComparison.OrdinalIgnoreCase)
        : label.StartsWith(query, StringComparison.OrdinalIgnoreCase);

    private static List<int> Indices(IReadOnlyList<string> labels, Func<string, bool> match) =>
        Enumerable.Range(0, labels.Count).Where(i => match(labels[i])).ToList();
}
