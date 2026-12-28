using System;
using System.Collections.Generic;
using System.Text;

namespace MercHavoc.Core.Text;

/// <summary>
///     The capitals of a label, as the game writes its own ("Mag Size"): every word has one but the small words, which have
///     one only at the start: "Deliver the Strongbox", "Long-Range Radar".
/// </summary>
public static class LabelCase
{
    private static readonly HashSet<string> SmallWords = new(StringComparer.Ordinal)
    {
        "a", "an", "and", "at", "by", "for", "from", "in", "of", "on", "or", "per", "the", "to", "with"
    };

    /// <summary><paramref name="text" /> with a label's capitals. Capitals it has are kept, and placeholders in braces stay as they are.</summary>
    public static string Of(string text)
    {
        var words = text.Split(' ');
        for (var i = 0; i < words.Length; i++)
            if (i == 0 || !SmallWords.Contains(words[i]))
                words[i] = Word(words[i]);
        return string.Join(" ", words);
    }

    // The word with a capital on each of its parts between hyphens.
    private static string Word(string word)
    {
        var capitals = new StringBuilder(word);
        for (var i = 0; i < word.Length; i++)
            if (i == 0 || word[i - 1] == '-')
                capitals[i] = char.ToUpperInvariant(word[i]);
        return capitals.ToString();
    }
}
