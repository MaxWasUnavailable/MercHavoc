using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Factions;

namespace MercHavoc.Core.Contracts;

/// <summary>What the conditions of briefing lines (<see cref="FactCondition" />) can ask of a contract.</summary>
public static class BriefingCondition
{
    /// <summary>The condition key of the difficulty range.</summary>
    public const string DifficultyKey = "difficulty";

    /// <summary>The condition keys matched against a contract's facts (<see cref="Facts" />).</summary>
    public static readonly IReadOnlyList<string> Keys = ["template", "type", "employer", "employerKind", "target", "targetKind", "region", "map", "objective"];

    /// <summary>
    ///     A contract's values per condition key: its template and mission type, employer and target ids and their kinds,
    ///     the sector (<c>region</c>) and name of its map, and the labels of its main objectives. Kinds come from <paramref name="content" />.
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
public sealed record BriefingLine(FactCondition When, string Text)
{
    /// <summary>What a list of lines without one needs, for error messages.</summary>
    internal static readonly string FallbackRule =
        $"a fallback line: one without conditions and without {string.Join(" or ", BriefingText.Optional.Select(o => $"{{{o}}}"))}";

    /// <summary>True when it fits any contract: it has no conditions and no optional placeholders (<see cref="BriefingText.Optional" />).</summary>
    public bool IsFallback => When.Count == 0 && BriefingText.Names(Text)?.Intersect(BriefingText.Optional).Any() == false;
}

/// <summary>
///     The briefing content: a contract's briefing is one of the lines of its template
///     (<see cref="ContractTemplate.Briefing" />), or of the general <paramref name="lines" /> if that has none. It is
///     picked among the lines that apply to the contract and can be filled from it (<see cref="BriefingText.Fill" />): of
///     those, the ones with the most conditions, one of them picked with a random sequence seeded from the contract's id,
///     so a contract always gets the same briefing.
/// </summary>
public sealed class BriefingContent(IReadOnlyList<BriefingLine> lines)
{
    /// <summary>The general lines, for contracts whose template has none of its own.</summary>
    public IReadOnlyList<BriefingLine> Lines { get; } = lines;

    /// <summary>The briefing for <paramref name="contract" />, or null if no line fits it.</summary>
    public string? Write(Contract contract, ContractContent content)
    {
        var choices = Choices(contract, content);
        return choices.Count == 0 ? null : SeededRandom.From(contract.Id).Pick(choices);
    }

    /// <summary>
    ///     The filled lines <see cref="Write" /> picks one of for <paramref name="contract" />: the most specific of those that
    ///     apply and can be filled.
    /// </summary>
    public IReadOnlyList<string> Choices(Contract contract, ContractContent content)
    {
        var facts = BriefingCondition.Facts(contract, content);
        var values = BriefingText.Values(contract, content);
        var plural = BriefingText.Plural(contract, content);
        var own = content.Template(contract.TemplateId)?.Briefing ?? [];
        var fitting = (own.Count > 0 ? own : Lines)
            .Where(l => l.When.Matches(facts, contract.Difficulty))
            .Select(l => (Specificity: l.When.Count, Text: BriefingText.Fill(l.Text, values, plural)))
            .Where(l => l.Text != null)
            .ToList();
        var specificity = fitting.Count == 0 ? 0 : fitting.Max(l => l.Specificity);
        return fitting.Where(l => l.Specificity == specificity).Select(l => l.Text!).ToList();
    }
}
