using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Worlds;

/// <summary>
///     The news content: the <paramref name="lines" /> for each kind of event. A line is written as briefings are
///     (<see cref="BriefingLine" />), with the placeholders and conditions of its event.
/// </summary>
public sealed class NewsContent(IReadOnlyDictionary<WarEventKind, IReadOnlyList<BriefingLine>> lines)
{
    /// <summary>The most characters a filled line can have.</summary>
    public const int MaxLength = 60;

    /// <summary>The placeholders whose value is a holder's name, which forms can agree with.</summary>
    public static readonly IReadOnlyList<string> Agreeing = ["holder", "attacker"];

    /// <summary>The lines for each kind of event.</summary>
    public IReadOnlyDictionary<WarEventKind, IReadOnlyList<BriefingLine>> Lines { get; } = lines;

    /// <summary>The placeholders the lines for <paramref name="kind" /> can use.</summary>
    public static IReadOnlyList<string> Placeholders(WarEventKind kind) => kind switch
    {
        WarEventKind.Contract => ["sector", "holder", "attacker", "outfit", "contract"],
        WarEventKind.Quiet => ["sector", "holder", "outfit"],
        _ => ["sector", "holder", "attacker", "outfit"]
    };

    /// <summary>
    ///     The lines that can tell of <paramref name="happened" />, each with its text filled in: those whose conditions it
    ///     meets and that aren't longer than <see cref="MaxLength" />.
    /// </summary>
    /// <param name="happened">What happened.</param>
    /// <param name="outfit">The outfit's name.</param>
    /// <param name="contract">The contract's name, for an event that has one.</param>
    public IReadOnlyList<(BriefingLine Line, string Text)> Choices(WarEvent happened, string outfit, string? contract)
    {
        var facts = Facts(happened);
        var values = new Dictionary<string, string?>
        {
            ["sector"] = happened.Sector.Name, ["holder"] = happened.Holder.Label, ["attacker"] = happened.Attacker?.Label,
            ["outfit"] = outfit, ["contract"] = contract
        };
        var plural = new[] { ("holder", happened.Holder), ("attacker", happened.Attacker) }
            .Where(p => p.Item2?.Factions[0].Plural == true).Select(p => p.Item1).ToList();
        return (Lines.TryGetValue(happened.Kind, out var lines) ? lines : [])
            .Where(line => line.When.Matches(facts, 0))
            .Select(line => (Line: line, Text: BriefingText.Fill(line.Text, values, plural, [], Agreeing)))
            .Where(choice => choice.Text is { Length: <= MaxLength })
            .Select(choice => (choice.Line, choice.Text!)).ToList();
    }

    /// <summary>The values a condition of a line for <paramref name="kind" /> can have in <paramref name="world" />, by its key.</summary>
    internal static IReadOnlyDictionary<string, HashSet<string>?> Known(WarEventKind kind, World world)
    {
        var holders = world.Holders.Select(h => h.Id).ToHashSet();
        var known = new Dictionary<string, HashSet<string>?>
        {
            ["sector"] = world.Sectors.Select(s => s.Id).ToHashSet(),
            ["biome"] = world.Sectors.Select(s => s.Biome).ToHashSet(),
            ["holder"] = holders
        };
        if (kind != WarEventKind.Quiet)
            known["attacker"] = holders;
        return known;
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Facts(WarEvent happened) => new Dictionary<string, IReadOnlyList<string>>
    {
        ["sector"] = [happened.Sector.Id],
        ["biome"] = [happened.Sector.Biome],
        ["holder"] = [happened.Holder.Id],
        ["attacker"] = happened.Attacker == null ? [] : [happened.Attacker.Id]
    };
}
