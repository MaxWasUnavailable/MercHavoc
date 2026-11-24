using System;
using System.Linq;

namespace MercHavoc.ModMenu.Model;

/// <summary>Mod authors' texts at a length the menu can show, without control characters.</summary>
internal static class PlainText
{
    private const string Ellipsis = "...";

    /// <summary><paramref name="text" /> on one line of at most <paramref name="length" /> characters.</summary>
    public static string Line(string? text, int length = 60) => Cut(Clean(text ?? ""), length);

    /// <summary><paramref name="text" /> in at most <paramref name="lines" /> lines without empty ones, of at most <paramref name="length" /> characters in all.</summary>
    public static string Block(string? text, int length = 500, int lines = 8) =>
        Cut(string.Join("\n", (text ?? "").Split('\n').Select(Clean).Where(line => line.Length > 0).Take(lines)), length);

    // Each run of white space and control characters is a single space.
    private static string Clean(string text) =>
        string.Join(" ", new string(text.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Cut(string text, int length) => text.Length <= length ? text : text.Substring(0, length - Ellipsis.Length).TrimEnd() + Ellipsis;
}
