using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MercHavoc.Core.Saves;

/// <summary>
///     Identifies a company save slot. The id doubles as the slot's folder name, so it is limited to letters,
///     digits, '-' and '_', and can't be a Windows device name.
/// </summary>
public sealed record SlotId
{
    private const string FallbackId = "company";

    private static readonly Regex ValidId = new(@"^[A-Za-z0-9_-]{1,64}\z");
    private static readonly Regex ReservedName = new(@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\z", RegexOptions.IgnoreCase);
    private static readonly Regex IdUnsafeRun = new("[^A-Za-z0-9]+");

    private SlotId(string value) => Value = value;

    /// <summary>The slot id, safe to use as a single folder name.</summary>
    public string Value { get; }

    /// <summary>Parses <paramref name="value" /> into a slot id; returns false if it isn't a valid id.</summary>
    public static bool TryParse(string? value, out SlotId? slot)
    {
        slot = value != null && ValidId.IsMatch(value) && !ReservedName.IsMatch(value) ? new SlotId(value) : null;
        return slot != null;
    }

    /// <summary>
    ///     Derives a new slot id from a company name: ASCII letters and digits joined by '-', with a numeric suffix
    ///     when the id is already in <paramref name="taken" />. Folder names compare case-insensitively.
    /// </summary>
    public static SlotId ForName(CompanyName name, IEnumerable<SlotId> taken)
    {
        var takenIds = new HashSet<string>(taken.Select(id => id.Value), StringComparer.OrdinalIgnoreCase);
        var stem = IdUnsafeRun.Replace(name.Value, "-").Trim('-');
        if (stem.Length == 0)
            stem = FallbackId;
        if (stem.Length > CompanyName.MaxLength)
            stem = stem.Substring(0, CompanyName.MaxLength).TrimEnd('-');

        var candidate = stem;
        SlotId? slot;
        for (var suffix = 2; !TryParse(candidate, out slot) || takenIds.Contains(candidate); suffix++)
            candidate = $"{stem}-{suffix}";

        return slot!;
    }

    /// <inheritdoc />
    public override string ToString() => Value;
}
