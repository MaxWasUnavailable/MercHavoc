using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Text;

namespace MercHavoc.Core.Comms;

/// <summary>
///     The text of a comms line, in the syntax of briefings (<see cref="BriefingText" />) with placeholders of its own. A
///     placeholder for a phrase rather than a name, such as <c>{target.short}</c>, is capitalised where it starts a
///     sentence; an ellipsis doesn't end one.
/// </summary>
public static class CommsText
{
    /// <summary>The placeholders every line can use.</summary>
    public static readonly IReadOnlyList<string> Placeholders =
        [..BriefingText.Placeholders.Where(p => p is not ("days" or "objective")), "employer.short", "target.short", "unit", "outfit"];

    // Starts the name of a phrase's capitalised value.
    private const string Capital = "^";

    private static readonly IReadOnlyList<string> Phrases = ["employer.short", "target.short", "section"];

    private static readonly Regex PhraseAtSentenceStart =
        new(@"(?<=^|(?<!\.\.)[.!?]\s+)\{(?=(?:" + string.Join("|", Phrases.Select(Regex.Escape)) + @")\})");

    /// <summary>The placeholders' values in <paramref name="situation" />; null where it has none.</summary>
    public static IReadOnlyDictionary<string, string?> Values(CommsSituation situation)
    {
        var contract = situation.Contract;
        var values = BriefingText.Values(contract).ToDictionary(v => v.Key, v => v.Value);
        values["employer.short"] = situation.Contracts.Faction(contract.EmployerId)?.Short ?? contract.EmployerName;
        values["target.short"] = situation.Contracts.Faction(contract.TargetId)?.Short ?? contract.TargetName;
        values["unit"] = situation.Unit;
        values["outfit"] = situation.Outfit;
        values["objective"] = situation.Objective;
        values["squadmate"] = situation.Squadmate;
        values["escorted"] = situation.Escorted;
        values["section"] = situation.Section;
        values["kill"] = situation.Kill;
        foreach (var phrase in Phrases)
            values[Capital + phrase] = values[phrase] is { } value ? Formats.Capitalised(value) : null;
        return values;
    }

    /// <summary>
    ///     <paramref name="text" /> filled from <paramref name="values" /> (<see cref="Values" />) as a briefing line is
    ///     (<see cref="BriefingText.Fill" />), phrases capitalised at the start of a sentence; null if it can't be.
    /// </summary>
    public static string? Fill(string text, IReadOnlyDictionary<string, string?> values, IReadOnlyCollection<string> plural) =>
        BriefingText.Fill(PhraseAtSentenceStart.Replace(text, "{" + Capital), values, plural);
}
