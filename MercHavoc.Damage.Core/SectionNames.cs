using System.Linq;

namespace MercHavoc.Damage.Core;

/// <summary>How the player reads a weapon section's name: "left arm" for <c>arm-left</c>, "torso turret" for <c>torso-turret</c>.</summary>
public static class SectionNames
{
    /// <summary>
    ///     The player-facing name of <paramref name="section" /> (a name from the section map or arm discovery, see
    ///     <see cref="SectionDefinition.Name" />), in lower case: an arm's side comes first, the other words keep their order.
    /// </summary>
    public static string Display(string section)
    {
        var words = section.Split('-');
        if (words.Length >= 2 && words[0] == "arm" && words[1] is "left" or "right")
            words = new[] { words[1], words[0] }.Concat(words.Skip(2)).ToArray();
        return string.Join(" ", words);
    }

    /// <summary><see cref="Display" /> as a label, with a capital on each word: "Left Arm".</summary>
    public static string Label(string section) =>
        string.Join(" ", Display(section).Split(' ').Select(word => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word.Substring(1)));
}
