using System.Linq;
using System.Text.RegularExpressions;

namespace MercHavoc.Core.Units;

/// <summary>
///     The rules of a unit's nickname, the name the player gives it in place of its default name, and of the callsign the
///     player gives a pilot: trimmed, single-spaced, without markup, control characters or broken surrogate pairs, and at
///     most <see cref="MaxLength" /> characters, cut between whole characters.
/// </summary>
public static class UnitNickname
{
    /// <summary>The longest nickname, which fits a squad strip row, the Unit Bay's detail header and a unit's hover card.</summary>
    public const int MaxLength = 20;

    private static readonly Regex Whitespace = new(@"\s+");

    /// <summary>
    ///     The nickname <paramref name="text" /> gives a unit named <paramref name="defaultName" />, cut to
    ///     <see cref="MaxLength" />; null, no nickname, when it is empty or the default name.
    /// </summary>
    public static string? Normalize(string? text, string defaultName)
    {
        var source = text ?? "";
        var kept = new string(source.Where((_, i) => Keeps(source, i)).ToArray());
        var nickname = Whitespace.Replace(kept.Trim(), " ");
        if (nickname.Length == 0 || nickname == defaultName)
            return null;
        if (nickname.Length <= MaxLength)
            return nickname;
        var cut = char.IsHighSurrogate(nickname[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
        return nickname.Substring(0, cut).TrimEnd();
    }

    // Whether the character at index is kept: whitespace or a printable character other than markup, and a surrogate
    // only as half of a pair.
    private static bool Keeps(string text, int index)
    {
        var c = text[index];
        if ((char.IsControl(c) && !char.IsWhiteSpace(c)) || c is '<' or '>')
            return false;
        if (char.IsHighSurrogate(c))
            return char.IsSurrogatePair(text, index);
        if (char.IsLowSurrogate(c))
            return index > 0 && char.IsSurrogatePair(text, index - 1);
        return true;
    }
}
