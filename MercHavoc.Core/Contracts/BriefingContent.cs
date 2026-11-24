using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Factions;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     When a briefing line applies: for each condition key, the values one of which the contract must have, and the
///     difficulty range it must be in. A line without conditions applies to every contract.
/// </summary>
/// <param name="Values">Allowed values per condition key (<see cref="Keys" />).</param>
/// <param name="Difficulty">The allowed difficulty range, or null for any.</param>
public sealed record BriefingCondition(IReadOnlyDictionary<string, IReadOnlyList<string>> Values, IntRange? Difficulty)
{
    /// <summary>The condition key of the difficulty range.</summary>
    public const string DifficultyKey = "difficulty";

    /// <summary>The condition keys matched against a contract's facts (<see cref="Facts" />).</summary>
    public static readonly IReadOnlyList<string> Keys = ["template", "type", "employer", "employerKind", "target", "targetKind", "region", "map", "objective"];

    /// <summary>How specific the condition is: the number of conditions.</summary>
    public int Count => Values.Count + (Difficulty == null ? 0 : 1);

    /// <summary>True if a contract with <paramref name="facts" /> and <paramref name="difficulty" /> meets every condition.</summary>
    public bool Matches(IReadOnlyDictionary<string, IReadOnlyList<string>> facts, int difficulty) =>
        Values.All(c => facts.TryGetValue(c.Key, out var values) && values.Any(c.Value.Contains)) &&
        (Difficulty == null || (difficulty >= Difficulty.Min && difficulty <= Difficulty.Max));

    /// <summary>
    ///     A contract's values per condition key: its template and mission type, employer and target ids and their kinds,
    ///     its region and map, and the labels of its main objectives. Kinds come from <paramref name="content" />.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Facts(Contract contract, ContractContent content) =>
        new Dictionary<string, IReadOnlyList<string>>
        {
            ["template"] = [contract.TemplateId],
            ["type"] = Set(contract.Type),
            ["employer"] = [contract.EmployerId],
            ["employerKind"] = Set(content.Employer(contract.EmployerId)?.Kind),
            ["target"] = [contract.TargetId],
            ["targetKind"] = Set(content.Faction(contract.TargetId)?.Kind),
            ["region"] = [contract.Region],
            ["map"] = [contract.Map],
            ["objective"] = contract.Objectives.Where(o => o.Required).Select(o => o.Label).ToList()
        };

    /// <summary>
    ///     Every value a contract from <paramref name="content" /> can have per condition key; null, any value, for what comes
    ///     from templates when some are left out (<see cref="ContractContent.IsPartial" />).
    /// </summary>
    public static IReadOnlyDictionary<string, HashSet<string>?> Known(ContractContent content) =>
        Known(content.IsPartial ? null : content.Templates, content.Employers, content.Factions);

    /// <summary>
    ///     Every value a contract from <paramref name="template" /> can have per condition key, with its factions among
    ///     <paramref name="factions" />.
    /// </summary>
    public static IReadOnlyDictionary<string, HashSet<string>?> Known(ContractTemplate template, IReadOnlyList<Faction> factions) => Known(
        [template], factions.Where(f => template.Employers.Contains(f.Id)).ToList(), factions.Where(f => template.Targets.Contains(f.Id)).ToList());

    // A label with placeholders is no value: it reads differently from contract to contract.
    private static IReadOnlyDictionary<string, HashSet<string>?> Known(IReadOnlyList<ContractTemplate>? templates, IReadOnlyList<Faction> employers,
        IReadOnlyList<Faction> targets) => new Dictionary<string, HashSet<string>?>
    {
        ["template"] = templates?.Select(t => t.Id).ToHashSet(),
        ["type"] = templates?.Select(t => t.Type).ToHashSet(),
        ["employer"] = employers.Select(e => e.Id).ToHashSet(),
        ["employerKind"] = employers.Select(e => e.Kind).Where(k => k != "").ToHashSet(),
        ["target"] = targets.Select(f => f.Id).ToHashSet(),
        ["targetKind"] = targets.Select(f => f.Kind).Where(k => k != "").ToHashSet(),
        ["region"] = templates?.Select(t => t.Region).ToHashSet(),
        ["map"] = templates?.Select(t => t.Map).ToHashSet(),
        ["objective"] = templates?.SelectMany(t => t.Objectives).Where(o => o.Required && !o.Label.Contains('{')).Select(o => o.Label).ToHashSet()
    };

    private static IReadOnlyList<string> Set(string? value) => string.IsNullOrEmpty(value) ? [] : [value!];
}

/// <summary>A briefing line: its text with placeholders (<see cref="BriefingText" />) and when it applies.</summary>
public sealed record BriefingLine(BriefingCondition When, string Text)
{
    /// <summary>What a list of lines without one needs, for error messages.</summary>
    internal static readonly string FallbackRule =
        $"a fallback line: one without conditions and without {string.Join(" or ", BriefingText.Optional.Select(o => $"{{{o}}}"))}";

    /// <summary>True when it fits any contract: it has no conditions and no optional placeholders (<see cref="BriefingText.Optional" />).</summary>
    public bool IsFallback => When.Count == 0 && BriefingText.Names(Text)?.Intersect(BriefingText.Optional).Any() == false;
}

/// <summary>A part of a briefing, such as its opening: a briefing takes one of its lines.</summary>
/// <param name="Name">Name for content authors.</param>
/// <param name="Lines">The lines to pick from.</param>
public sealed record BriefingPart(string Name, IReadOnlyList<BriefingLine> Lines);

/// <summary>
///     The briefing content: a briefing is one line of each part, in order. A part's line is picked among the lines that
///     apply to the contract and can be filled from it (<see cref="BriefingText.Fill" />): of those, the ones with the
///     most conditions, one of them picked with a random sequence seeded from the contract's id, so a contract always
///     gets the same briefing. The lines of a contract's template (<see cref="ContractTemplate.Briefing" />), if it has any,
///     stand in for those of the <see cref="TaskPart" />.
/// </summary>
public sealed class BriefingContent(IReadOnlyList<BriefingPart> parts)
{
    /// <summary>The name of the part whose lines a template's own stand in for.</summary>
    public const string TaskPart = "task";

    /// <summary>The parts, in briefing order.</summary>
    public IReadOnlyList<BriefingPart> Parts { get; } = parts;

    /// <summary>
    ///     The briefing for <paramref name="contract" />: one line per part joined with spaces, a part without a fitting
    ///     line or with an empty one left out; null if that leaves nothing.
    /// </summary>
    public string? Write(Contract contract, ContractContent content)
    {
        var random = SeededRandom.From(contract.Id);
        var lines = Choices(contract, content).Where(c => c.Count > 0).Select(random.Pick).Where(text => text != "").ToList();
        return lines.Count == 0 ? null : string.Join(" ", lines);
    }

    /// <summary>
    ///     Per part, in briefing order, the filled lines <see cref="Write" /> picks one of for <paramref name="contract" />:
    ///     the most specific of those that apply and can be filled; none for a part without such a line.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<string>> Choices(Contract contract, ContractContent content)
    {
        var facts = BriefingCondition.Facts(contract, content);
        var values = BriefingText.Values(contract);
        var plural = BriefingText.Plural(contract, content);
        var own = content.Template(contract.TemplateId)?.Briefing ?? [];
        return Parts.Select(part =>
        {
            var fitting = (part.Name == TaskPart && own.Count > 0 ? own : part.Lines)
                .Where(l => l.When.Matches(facts, contract.Difficulty))
                .Select(l => (Specificity: l.When.Count, Text: BriefingText.Fill(l.Text, values, plural)))
                .Where(l => l.Text != null)
                .ToList();
            var specificity = fitting.Count == 0 ? 0 : fitting.Max(l => l.Specificity);
            return (IReadOnlyList<string>)fitting.Where(l => l.Specificity == specificity).Select(l => l.Text!).ToList();
        }).ToList();
    }
}
