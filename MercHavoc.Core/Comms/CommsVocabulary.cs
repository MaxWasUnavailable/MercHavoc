using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Forces;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Comms;

/// <summary>What comms lines can refer to, from the other content.</summary>
/// <param name="contracts">The contract content.</param>
/// <param name="standing">The standing rules, whose bands are the standing words.</param>
/// <param name="recipes">The force recipes, whose squad patterns can be inbound; null if there are none.</param>
/// <param name="forces">The hand-written forces, whose squads can be inbound; null if there are none.</param>
/// <param name="unitNames">The names a unit, a squadmate or an enemy can have, besides a nickname (<see cref="UnitNickname" />).</param>
public sealed class CommsVocabulary(ContractContent contracts, StandingRules standing, ForceRecipes? recipes, ForceContent? forces,
    IReadOnlyList<string> unitNames)
{
    private readonly IReadOnlyDictionary<string, string?> _longest = new Dictionary<string, string?>
    {
        ["contract"] = Longest(contracts.Templates.Select(t => t.Name)),
        ["employer"] = Longest(contracts.Employers.Select(f => f.Name)),
        ["target"] = Longest(contracts.Factions.Select(f => f.Name)),
        ["employer.short"] = Longest(contracts.Employers.Select(Said)),
        ["target.short"] = Longest(contracts.Factions.Select(Said)),
        ["map"] = Longest(contracts.Templates.Select(t => t.Map)),
        ["region"] = Longest(contracts.Templates.Select(t => t.Region)),
        ["objective"] = Longest(contracts.Templates.SelectMany(t => t.Objectives).Select(o => o.Label)),
        ["difficulty"] = "10",
        ["pay"] = "999,999 Scrip",
        ["bonus"] = "99,999 Scrip",
        ["salvage"] = "100%",
        ["timeLimit"] = "99",
        ["unit"] = Longest([..unitNames, Nickname]),
        ["squadmate"] = Longest([..unitNames, Nickname]),
        ["kill"] = Longest(unitNames),
        ["section"] = "torso turret",
        ["outfit"] = new string('x', OutfitName.MaxLength)
    };

    /// <summary>The contract content.</summary>
    public ContractContent Contracts { get; } = contracts;

    /// <summary>
    ///     Every value a situation can have per condition key matched against words (<see cref="CommsSituation.Facts" />); null,
    ///     any value, as in <see cref="BriefingCondition.Known(ContractContent)" />.
    /// </summary>
    public IReadOnlyDictionary<string, HashSet<string>?> Known { get; } = new Dictionary<string, HashSet<string>?>(BriefingCondition.Known(contracts))
    {
        ["standing"] = standing.Bands.Select(b => b.Name).ToHashSet(),
        ["targetStanding"] = standing.Bands.Select(b => b.Name).ToHashSet(),
        ["bonus"] = ["yes", "no"],
        ["inbound"] = new[]
        {
            recipes?.Patterns.Select(p => p.Id) ?? [], forces?.Squads.Select(s => s.Id) ?? [], contracts.Factions.SelectMany(f => f.Squads).Select(s => s.Id)
        }.SelectMany(ids => ids).ToHashSet()
    };

    /// <summary>The most characters <paramref name="text" /> can have filled; 0 if it can't be.</summary>
    public int MaxLength(string text) =>
        new[] { [], ["employer"], ["target"], new[] { "employer", "target" } }.Max(plural => BriefingText.Fill(text, _longest, plural)?.Length ?? 0);

    private static readonly string Nickname = new('x', UnitNickname.MaxLength);

    private static string Said(Faction faction) => faction.Short ?? faction.Name;

    private static string? Longest(IEnumerable<string> values) => values.OrderByDescending(v => v.Length).FirstOrDefault();
}
