using System.Text.RegularExpressions;

namespace MercHavoc.Core.Saves;

/// <summary>
///     Identifies a company save slot. The id doubles as the slot's folder name, so it is limited to letters,
///     digits, '-' and '_'.
/// </summary>
public sealed record SlotId
{
    private static readonly Regex ValidId = new(@"^[A-Za-z0-9_-]{1,64}\z");

    private SlotId(string value) => Value = value;

    /// <summary>The slot id, safe to use as a single folder name.</summary>
    public string Value { get; }

    /// <summary>Parses <paramref name="value" /> into a slot id; returns false if it isn't a valid id.</summary>
    public static bool TryParse(string? value, out SlotId? slot)
    {
        slot = value != null && ValidId.IsMatch(value) ? new SlotId(value) : null;
        return slot != null;
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
