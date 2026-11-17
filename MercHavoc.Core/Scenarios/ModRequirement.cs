using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Scenarios;

/// <summary>
///     The opt-in that lets content use JSON-modded items. A modded item's identifier is <c>mod:&lt;id&gt;</c>; an entry
///     of a content file names one only when its <c>requires</c> list names it too, and is skipped while a required item
///     isn't installed (<see cref="ContentCatalog.Missing" />). Anything the mod picks by itself leaves modded items out
///     (<see cref="IsExcluded" />).
/// </summary>
public static class ModRequirement
{
    /// <summary>The prefix of a modded item's identifier.</summary>
    public const string Prefix = "mod:";

    /// <summary>True if <paramref name="item" /> is the identifier of a modded item.</summary>
    public static bool IsModId(string? item) => item != null && item.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     The problems with an entry's <paramref name="requires" /> list, each starting with <paramref name="where" />: every
    ///     requirement must be <c>mod:&lt;id&gt;</c>, used once, the list can't be empty, and each of the entry's
    ///     <paramref name="named" /> items that is a modded item must be in it.
    /// </summary>
    public static IReadOnlyList<string> Problems(IReadOnlyList<string?>? requires, string where, params string?[] named)
    {
        var errors = new List<string>();
        if (requires is { Count: 0 })
            errors.Add($"{where}: requires is empty; leave it out instead");
        foreach (var requirement in requires ?? [])
            if (requirement == null || !IsModId(requirement) || requirement.Length == Prefix.Length || requirement.Any(char.IsWhiteSpace))
                errors.Add($"{where}: requirement '{requirement}' isn't a mod item; expected \"{Prefix}<id>\"");
        foreach (var duplicate in (requires ?? []).Where(r => r != null).GroupBy(r => r!, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            errors.Add($"{where}: requirement '{duplicate.Key}' is listed more than once");
        foreach (var item in named.Where(IsModId).Distinct(StringComparer.OrdinalIgnoreCase))
            if (!(requires ?? []).Contains(item, StringComparer.OrdinalIgnoreCase))
                errors.Add($"{where}: '{item}' is a mod item; the entry needs \"requires\": [\"{item}\"]");
        return errors;
    }

    /// <summary>
    ///     The default exclusion: a modded item is left out of whatever the mod picks by itself unless content opted it in
    ///     (<paramref name="optedIn" /> holds the identifiers content names with <c>requires</c>).
    /// </summary>
    public static bool IsExcluded(bool modded, string item, IReadOnlyCollection<string> optedIn) =>
        modded && !optedIn.Contains(item, StringComparer.OrdinalIgnoreCase);
}
