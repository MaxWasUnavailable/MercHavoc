using System.Text.RegularExpressions;

namespace MercHavoc.Core.Saves;

/// <summary>
///     An outfit's display name: trimmed, single-spaced and at most <see cref="MaxLength" /> characters.
/// </summary>
public sealed record OutfitName
{
    /// <summary>The longest name the title screen's outfit list shows in full.</summary>
    public const int MaxLength = 40;

    private static readonly Regex Whitespace = new(@"\s+");

    private OutfitName(string value) => Value = value;

    /// <summary>The normalised name.</summary>
    public string Value { get; }

    /// <summary>Normalises <paramref name="value" /> into an outfit name; returns false if it is empty or too long.</summary>
    public static bool TryParse(string? value, out OutfitName? name)
    {
        var normalized = value == null ? "" : Whitespace.Replace(value.Trim(), " ");
        name = normalized.Length is > 0 and <= MaxLength ? new OutfitName(normalized) : null;
        return name != null;
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
