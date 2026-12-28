using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Text;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The text of briefing lines, objective labels and notices: words with placeholders in braces, such as
///     <c>{employer}</c>, filled from a contract, and forms that agree in number with a faction placeholder, such as
///     <c>{target:has|have}</c>: the text before the bar for a faction whose name is singular, the text after it for one
///     whose name is plural (<see cref="Faction.Plural" />). A template's own texts also have its vars (<see cref="ContractTemplate.Vars" />) as
///     placeholders. A phrase (<see cref="Phrases" />) is capitalised where it starts a sentence; an ellipsis doesn't end one.
///     A line is only filled when it is well-formed and every placeholder in it has a value, so a filled line never shows
///     braces.
/// </summary>
public static class BriefingText
{
    /// <summary>The placeholders a line can use.</summary>
    public static readonly IReadOnlyList<string> Placeholders =
    [
        "contract", "employer", "employer.short", "target", "target.short", "map", "region", "objective", "difficulty", "days", "pay", "bonus", "salvage",
        "timeLimit"
    ];

    /// <summary>The placeholders a contract can lack: <c>timeLimit</c> without a time limit, <c>bonus</c> without bonus objectives.</summary>
    public static readonly IReadOnlyList<string> Optional = ["timeLimit", "bonus"];

    /// <summary>
    ///     The placeholders objective labels and notices can use: those every contract has a value for, without
    ///     <c>objective</c>, whose value is the labels.
    /// </summary>
    public static readonly IReadOnlyList<string> Always = Placeholders.Except(Optional).Except(["objective"]).ToList();

    /// <summary>The placeholders whose value is a phrase, such as "the Militia" (<see cref="Faction.Short" />), rather than a name.</summary>
    public static readonly IReadOnlyList<string> Phrases = ["employer.short", "target.short"];

    /// <summary>The placeholders whose value is a faction name, which forms can agree with.</summary>
    public static readonly IReadOnlyList<string> Agreeing = ["employer", "target"];

    private static readonly Regex SentenceStart = new(@"(^|(?<!\.\.)[.!?]\s+)\z");

    /// <summary>
    ///     True if <paramref name="name" />, as written between braces, is one of <paramref name="placeholders" /> or a form
    ///     agreeing with one of <paramref name="agreeing" /> (default <see cref="Agreeing" />).
    /// </summary>
    public static bool IsKnown(string name, IReadOnlyCollection<string> placeholders, IReadOnlyCollection<string>? agreeing = null) =>
        placeholders.Contains(name) || Form(name, agreeing ?? Agreeing) != null;

    /// <summary>
    ///     The problems of <paramref name="text" />, which can use <paramref name="placeholders" /> and forms agreeing with
    ///     <paramref name="agreeing" /> (default <see cref="Agreeing" />).
    /// </summary>
    public static IEnumerable<string> Problems(string text, IReadOnlyCollection<string> placeholders, IReadOnlyCollection<string>? agreeing = null) =>
        Names(text) is { } names
            ? names.Where(n => !IsKnown(n, placeholders, agreeing)).Distinct().Select(n => n.Contains(':')
                ? $"{{{n}}} isn't a form: write {string.Join(" or ", (agreeing ?? Agreeing).Select(a => $"{{{a}:singular|plural}}"))}"
                : $"unknown placeholder {{{n}}}")
            : ["a brace isn't matched; braces only enclose placeholders"];

    /// <summary>The faction placeholders whose faction in <paramref name="content" /> has a plural name.</summary>
    public static IReadOnlyCollection<string> Plural(Contract contract, ContractContent content) =>
        new[] { ("employer", contract.EmployerId), ("target", contract.TargetId) }
            .Where(p => content.Faction(p.Item2)?.Plural == true).Select(p => p.Item1).ToList();

    /// <summary>
    ///     The placeholders' values for <paramref name="contract" />, whose factions are in <paramref name="content" />, its
    ///     vars' among them; null where it has none.
    /// </summary>
    public static IReadOnlyDictionary<string, string?> Values(Contract contract, ContractContent content) => new Dictionary<string, string?>(contract.Vars!)
    {
        ["contract"] = contract.Name,
        ["employer"] = contract.EmployerName,
        ["employer.short"] = content.Faction(contract.EmployerId)?.Short ?? contract.EmployerName,
        ["target"] = contract.TargetName,
        ["target.short"] = content.Faction(contract.TargetId)?.Short ?? contract.TargetName,
        ["map"] = contract.Map,
        ["region"] = contract.Region,
        ["objective"] = string.Join(", then ", contract.Objectives.Where(o => o.Required).GroupBy(o => o.Stage).OrderBy(g => g.Key)
            .Select(g => string.Join(", ", g.Select(o => o.Label).Distinct()))),
        ["difficulty"] = contract.Difficulty.ToString(CultureInfo.InvariantCulture),
        ["days"] = contract.Days.ToString(CultureInfo.InvariantCulture),
        ["pay"] = Formats.Scrip(contract.Pay),
        ["bonus"] = contract.Bonuses.Any(o => !o.Hidden) ? Formats.Scrip(contract.BonusPerObjective) : null,
        ["salvage"] = $"{contract.SalvageSharePercent}%",
        ["timeLimit"] = contract.TimeLimitSeconds is { } seconds ? (seconds / 60).ToString(CultureInfo.InvariantCulture) : null
    };

    /// <summary>
    ///     <paramref name="contract" /> with the labels of its objectives and the notices of its force filled. The words of
    ///     its vars have a label's capitals in labels ("Destroy the Road Boss's Crew").
    /// </summary>
    public static Contract Filled(Contract contract, ContractContent content)
    {
        var values = Values(contract, content);
        var labelValues = values.ToDictionary(value => value.Key, value => contract.Vars.TryGetValue(value.Key, out var word) ? LabelCase.Of(word) : value.Value);
        var plural = Plural(contract, content);
        return contract with
        {
            Objectives = contract.Objectives.Select(o => o with
            {
                Label = Label(o.Label)!, Notice = Text(o.Notice),
                Spec = o.Spec == null ? null : o.Spec with { DeliverLabel = Label(o.Spec.DeliverLabel), Prompt = Label(o.Spec.Prompt) }
            }).ToList(),
            Force = contract.Force == null
                ? null
                : contract.Force with { Reinforcements = contract.Force.Reinforcements.Select(r => r with { Notice = Text(r.Notice) }).ToList() }
        };

        string? Text(string? text) => text == null ? null : Fill(text, values, plural);
        string? Label(string? label) => label == null ? null : Fill(label, labelValues, plural);
    }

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
    ///     <paramref name="text" /> with its placeholders filled from <paramref name="values" /> and its forms agreeing
    ///     with the placeholders in <paramref name="plural" /> as plurals and with the others as singulars, or null if it is
    ///     malformed or a placeholder has no value (unknown, null or empty). The values of <paramref name="phrases" />
    ///     (default <see cref="Phrases" />) are capitalised at the start of a sentence. Forms can agree with
    ///     <paramref name="agreeing" /> (default <see cref="Agreeing" />).
    /// </summary>
    public static string? Fill(string text, IReadOnlyDictionary<string, string?> values, IReadOnlyCollection<string>? plural = null,
        IReadOnlyCollection<string>? phrases = null, IReadOnlyCollection<string>? agreeing = null)
    {
        if (Names(text) == null)
            return null;

        var filled = new StringBuilder();
        var position = 0;
        for (var start = text.IndexOf('{'); start >= 0; start = text.IndexOf('{', position))
        {
            var end = text.IndexOf('}', start);
            var name = text.Substring(start + 1, end - start - 1);
            string? value;
            if (Form(name, agreeing ?? Agreeing) is { } form)
                value = plural?.Contains(form.Placeholder) == true ? form.Plural : form.Singular;
            else if (!values.TryGetValue(name, out value) || string.IsNullOrEmpty(value))
                return null;
            else if ((phrases ?? Phrases).Contains(name) && SentenceStart.IsMatch(text.Substring(0, start)))
                value = Formats.Capitalised(value!);
            filled.Append(text, position, start - position).Append(value);
            position = end + 1;
        }

        return filled.Append(text, position, text.Length - position).ToString();
    }

    // The form written between braces as name, such as "target:has|have", which agrees with one of agreeing; null if it isn't one.
    private static AgreeingForm? Form(string name, IReadOnlyCollection<string> agreeing)
    {
        var colon = name.IndexOf(':');
        if (colon < 0)
            return null;
        var placeholder = name.Substring(0, colon);
        var forms = name.Substring(colon + 1).Split('|');
        return agreeing.Contains(placeholder) && forms.Length == 2 ? new AgreeingForm(placeholder, forms[0], forms[1]) : null;
    }

    private sealed record AgreeingForm(string Placeholder, string Singular, string Plural);
}
