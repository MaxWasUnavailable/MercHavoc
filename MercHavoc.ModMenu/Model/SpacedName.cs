using System.Text.RegularExpressions;

namespace MercHavoc.ModMenu.Model;

/// <summary>A config key as a name for the player.</summary>
internal static class SpacedName
{
    // Before a capital after a lower case letter ("Use|Modded", "Slot1|Key"), and before the last capital of a row of them
    // that starts a word ("HTTP|Server"), which a plural's isn't ("IDs").
    private static readonly Regex WordStart = new(@"(?<=\p{Ll}[0-9]*)(?=\p{Lu})|(?<=\p{Lu})(?=\p{Lu}(?!s(?!\p{Ll}))\p{Ll})");

    /// <summary>"Use Modded Units" for "UseModdedUnits"; a key with spaces of its own stays as it is.</summary>
    public static string Of(string key)
    {
        if (key.Length == 0 || key.Contains(" "))
            return key;
        var spaced = WordStart.Replace(key, " ");
        return spaced == key ? key : char.ToUpperInvariant(spaced[0]) + spaced.Substring(1);
    }
}
