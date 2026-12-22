using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Comms;

/// <summary>
///     The text of a comms line, in the syntax of briefings (<see cref="BriefingText" />) with placeholders of its own.
/// </summary>
public static class CommsText
{
    /// <summary>The placeholders every line can use.</summary>
    public static readonly IReadOnlyList<string> Placeholders =
        [..BriefingText.Placeholders.Where(p => p is not ("days" or "objective")), "unit", "outfit"];

    private static readonly IReadOnlyList<string> Phrases = [..BriefingText.Phrases, "section"];

    /// <summary>The placeholders' values in <paramref name="situation" />; null where it has none.</summary>
    public static IReadOnlyDictionary<string, string?> Values(CommsSituation situation)
    {
        var values = BriefingText.Values(situation.Contract, situation.Contracts).ToDictionary(v => v.Key, v => v.Value);
        values["unit"] = situation.Unit;
        values["outfit"] = situation.Outfit;
        values["objective"] = situation.Objective;
        values["squadmate"] = situation.Squadmate;
        values["escorted"] = situation.Escorted;
        values["section"] = situation.Section;
        values["kill"] = situation.Kill;
        return values;
    }

    /// <summary>
    ///     <paramref name="text" /> filled from <paramref name="values" /> (<see cref="Values" />) as a briefing line is
    ///     (<see cref="BriefingText.Fill" />), phrases capitalised at the start of a sentence; null if it can't be.
    /// </summary>
    public static string? Fill(string text, IReadOnlyDictionary<string, string?> values, IReadOnlyCollection<string> plural) =>
        BriefingText.Fill(text, values, plural, Phrases);
}
