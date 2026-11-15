using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Common.Commands;

/// <summary>
///     Named state values that plugins expose to the <c>dump-state</c> debug command.
/// </summary>
public static class DebugState
{
    private static readonly Dictionary<string, Func<object?>> ValuesByKey = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Registers or replaces the value reported under <paramref name="key" />; it is read on every dump.</summary>
    public static void Register(string key, Func<object?> value) => ValuesByKey[key] = value;

    /// <summary>Current values ordered by key; a failing getter reports its exception instead.</summary>
    public static IEnumerable<KeyValuePair<string, string>> Snapshot() =>
        ValuesByKey.OrderBy(e => e.Key, StringComparer.OrdinalIgnoreCase)
            .Select(e => new KeyValuePair<string, string>(e.Key, Read(e.Value)));

    private static string Read(Func<object?> value)
    {
        try
        {
            return value()?.ToString() ?? "null";
        }
        catch (Exception e)
        {
            return $"<{e.GetType().Name}: {e.Message}>";
        }
    }
}
