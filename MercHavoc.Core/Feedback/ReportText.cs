using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MercHavoc.Core.Feedback;

/// <summary>
///     Makes text fit for a report the player hands over. <see cref="Clean" /> takes text of the game, the mod or its
///     content down to one short line without file paths, e-mail addresses, Steam ids and the given identities;
///     <see cref="Name" /> and <see cref="Own" /> keep the player's own words.
/// </summary>
internal sealed class ReportText
{
    /// <summary>What stands in the place of something taken out.</summary>
    public const string Removed = "[removed]";

    private const int MaxLength = 120;
    private const int MinIdentityLength = 3;

    // E-mail addresses, paths and Steam ids. A path may hold spaces, so it goes up to the end of its text.
    private static readonly Regex[] Patterns =
    [
        new(@"[\w.+-]+@[\w.-]+"),
        new(@"(?:[A-Za-z]:[\\/]|%\w+%|~[\\/]|\\|(?<![\w/])/(?=\w+/)).*"),
        new(@"\b7656\d{13}\b|\bSTEAM_\d:\d:\d+|\[?\bU:1:\d+\]?", RegexOptions.IgnoreCase)
    ];

    private static readonly Regex Space = new(@"[\s\p{Cc}]+");

    private static readonly char[] LineEnds = ['\r', '\n', '\v', '\f', '\u0085', '\u2028', '\u2029'];

    // What opens a code block, which only the report's data may.
    private static readonly Regex Fence = new(@"([`~])\1{2,}");

    private readonly List<Regex> _patterns;

    /// <summary>
    ///     Text without <paramref name="identities" />, the names of the player's account and machine; those under three
    ///     letters are left alone.
    /// </summary>
    public ReportText(IEnumerable<string> identities) =>
        _patterns = Patterns.Concat(identities
            .Select(identity => identity.Trim())
            .Where(identity => identity.Length >= MinIdentityLength)
            .Select(identity => new Regex($@"(?<!\w){Regex.Escape(identity)}(?!\w)", RegexOptions.IgnoreCase))).ToList();

    /// <summary>The first line of <paramref name="text" />, shortened and without anything private.</summary>
    public string Clean(string? text)
    {
        var line = Name((text ?? "").Trim().Split(LineEnds)[0]);
        foreach (var pattern in _patterns)
            line = pattern.Replace(line, Removed);
        return line.Length <= MaxLength ? line : line.Substring(0, MaxLength) + "...";
    }

    /// <summary>The player's own <paramref name="name" /> of something, on one line and without code fences.</summary>
    public static string Name(string name) => Unfenced(Space.Replace(name, " ").Trim());

    /// <summary>The player's own <paramref name="text" />, with plain line ends and without code fences.</summary>
    public static string Own(string text) =>
        Unfenced(new string(text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\v', '\n').Where(c => c is '\n' or '\t' || !char.IsControl(c)).ToArray()).Trim());

    private static string Unfenced(string text) => Fence.Replace(text, "$1$1");
}
