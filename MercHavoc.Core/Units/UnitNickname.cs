using System.Linq;
using System.Text.RegularExpressions;

namespace MercHavoc.Core.Units;

/// <summary>
///     The rules of a unit's nickname, the name the player gives it in place of its default name: trimmed, single-spaced,
///     without markup or control characters and at most <see cref="MaxLength" /> characters.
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
        var kept = new string((text ?? "").Where(c => !char.IsControl(c) || char.IsWhiteSpace(c)).Where(c => c is not ('<' or '>')).ToArray());
        var nickname = Whitespace.Replace(kept.Trim(), " ");
        if (nickname.Length == 0 || nickname == defaultName)
            return null;
        return nickname.Length > MaxLength ? nickname.Substring(0, MaxLength).TrimEnd() : nickname;
    }
}
