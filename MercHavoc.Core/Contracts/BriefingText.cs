using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The text of a briefing line: words with placeholders in braces, such as <c>{employer}</c>, filled from a
///     contract. A line is only filled when it is well-formed and every placeholder in it has a value, so a filled line
///     never shows braces.
/// </summary>
public static class BriefingText
{
    /// <summary>The placeholders a line can use.</summary>
    public static readonly IReadOnlyList<string> Placeholders =
        ["contract", "employer", "target", "map", "region", "objective", "difficulty", "days", "pay", "bonus", "salvage", "timeLimit"];

    /// <summary>The placeholders a contract can lack: <c>timeLimit</c> without a time limit, <c>bonus</c> without bonus objectives.</summary>
    public static readonly IReadOnlyList<string> Optional = ["timeLimit", "bonus"];

    /// <summary>The placeholders' values for <paramref name="contract" />; null where it has none.</summary>
    public static IReadOnlyDictionary<string, string?> Values(Contract contract) => new Dictionary<string, string?>
    {
        ["contract"] = contract.Name,
        ["employer"] = contract.EmployerName,
        ["target"] = contract.TargetName,
        ["map"] = contract.Map,
        ["region"] = contract.Region,
        ["objective"] = string.Join(", ", contract.Objectives.Where(o => o.Required).Select(o => o.Label).Distinct()),
        ["difficulty"] = contract.Difficulty.ToString(CultureInfo.InvariantCulture),
        ["days"] = contract.Days.ToString(CultureInfo.InvariantCulture),
        ["pay"] = Scrip(contract.Pay),
        ["bonus"] = contract.Objectives.Any(o => !o.Required) ? Scrip(contract.BonusPerObjective) : null,
        ["salvage"] = $"{contract.SalvageSharePercent}%",
        ["timeLimit"] = contract.TimeLimitSeconds is { } seconds ? (seconds / 60).ToString(CultureInfo.InvariantCulture) : null
    };

    /// <summary>
    ///     The placeholders in <paramref name="text" /> in order, or null if a brace is unmatched (<c>{</c> without its
    ///     <c>}</c>, or a <c>}</c> on its own).
    /// </summary>
    public static IReadOnlyList<string>? Names(string text)
    {
        var names = new List<string>();
        var start = -1;
        for (var i = 0; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '{' when start >= 0:
                case '}' when start < 0:
                    return null;
                case '{':
                    start = i;
                    break;
                case '}':
                    names.Add(text.Substring(start + 1, i - start - 1));
                    start = -1;
                    break;
            }
        }

        return start < 0 ? names : null;
    }

    /// <summary>
    ///     <paramref name="text" /> with its placeholders filled from <paramref name="values" />, or null if it is malformed
    ///     or a placeholder has no value (unknown, null or empty).
    /// </summary>
    public static string? Fill(string text, IReadOnlyDictionary<string, string?> values)
    {
        if (Names(text) == null)
            return null;

        var filled = new StringBuilder();
        var position = 0;
        for (var start = text.IndexOf('{'); start >= 0; start = text.IndexOf('{', position))
        {
            var end = text.IndexOf('}', start);
            if (!values.TryGetValue(text.Substring(start + 1, end - start - 1), out var value) || string.IsNullOrEmpty(value))
                return null;
            filled.Append(text, position, start - position).Append(value);
            position = end + 1;
        }

        return filled.Append(text, position, text.Length - position).ToString();
    }

    private static string Scrip(int amount) => $"{amount.ToString("N0", CultureInfo.InvariantCulture)} Scrip";
}
