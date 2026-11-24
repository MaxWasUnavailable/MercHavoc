using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.ModMenu.Model;

/// <summary>
///     Takes the key the player presses, by <c>KeyCode</c> names: the first key pressed, or with modifiers the first key
///     that isn't one together with the modifiers held, or a modifier released alone.
/// </summary>
/// <param name="withModifiers">True to take a shortcut rather than a single key.</param>
internal sealed class KeyCapture(bool withModifiers)
{
    /// <summary>What an unset key or shortcut is written as.</summary>
    public const string None = "None";

    private static readonly HashSet<string> Modifiers =
        ["LeftControl", "RightControl", "LeftShift", "RightShift", "LeftAlt", "RightAlt", "AltGr", "LeftCommand", "RightCommand", "LeftMeta", "RightMeta", "LeftApple", "RightApple", "LeftWindows", "RightWindows"];

    private readonly HashSet<string> _seen = [];

    /// <summary>The text of the key or shortcut taken from this frame's keys, or null while there is none.</summary>
    public string? Next(IReadOnlyList<string> pressed, IReadOnlyList<string> held, IReadOnlyList<string> released)
    {
        if (!withModifiers)
            return pressed.FirstOrDefault();
        _seen.UnionWith(pressed);
        if (pressed.FirstOrDefault(key => !Modifiers.Contains(key)) is { } main)
            return string.Join(" + ", new[] { main }.Concat(held.Where(key => Modifiers.Contains(key))));
        return released.FirstOrDefault(key => Modifiers.Contains(key) && _seen.Contains(key)) is { } alone
            ? string.Join(" + ", new[] { alone }.Concat(held.Where(key => Modifiers.Contains(key) && key != alone)))
            : null;
    }
}
