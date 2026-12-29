using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>What a <see cref="FactCondition" /> is matched against.</summary>
/// <param name="Values">The values per key.</param>
/// <param name="Numbers">The numbers per key; a condition on one that is left out isn't met.</param>
/// <param name="Flags">The flags that are set.</param>
public sealed record Facts(
    IReadOnlyDictionary<string, IReadOnlyList<string>> Values,
    IReadOnlyDictionary<string, int> Numbers,
    IReadOnlyCollection<string> Flags);

/// <summary>
///     When a line of the content applies: for each key the values one of which the facts must have, the ranges their numbers
///     must be in, the flags that must all be set and those none of which may be. One without conditions always applies.
/// </summary>
/// <param name="Values">Allowed values per key.</param>
public sealed record FactCondition(IReadOnlyDictionary<string, IReadOnlyList<string>> Values)
{
    /// <summary>One that always applies.</summary>
    public static readonly FactCondition None = new(new Dictionary<string, IReadOnlyList<string>>());

    /// <summary>The allowed range per number key.</summary>
    public IReadOnlyDictionary<string, IntRange> Ranges { get; init; } = new Dictionary<string, IntRange>();

    /// <summary>The flags that must be set.</summary>
    public IReadOnlyList<string> Flags { get; init; } = [];

    /// <summary>The flags that must not be set.</summary>
    public IReadOnlyList<string> NotFlags { get; init; } = [];

    /// <summary>The allowed range of a contract's difficulty, or null for any.</summary>
    public IntRange? Difficulty => Ranges.TryGetValue(BriefingCondition.DifficultyKey, out var range) ? range : null;

    /// <summary>How specific it is: the number of conditions.</summary>
    public int Count => Values.Count + Ranges.Count + Flags.Count + NotFlags.Count;

    /// <summary>True if <paramref name="facts" /> meet every condition.</summary>
    public bool Matches(Facts facts) =>
        Values.All(c => facts.Values.TryGetValue(c.Key, out var values) && values.Any(c.Value.Contains)) &&
        Ranges.All(r => facts.Numbers.TryGetValue(r.Key, out var number) && number >= r.Value.Min && number <= r.Value.Max) &&
        Flags.All(facts.Flags.Contains) && !NotFlags.Any(facts.Flags.Contains);

    /// <summary>True if a contract with <paramref name="values" /> and <paramref name="difficulty" /> meets every condition.</summary>
    public bool Matches(IReadOnlyDictionary<string, IReadOnlyList<string>> values, int difficulty) =>
        Matches(new Facts(values, new Dictionary<string, int> { [BriefingCondition.DifficultyKey] = difficulty }, []));
}

/// <summary>What the conditions of a content file can ask for (<see cref="FactCondition" />).</summary>
/// <param name="Values">The values per key; null for any.</param>
internal sealed record KnownFacts(IReadOnlyDictionary<string, HashSet<string>?> Values)
{
    /// <summary>The key of the ranges of standing, by faction id.</summary>
    public const string StandingKey = "standing";

    private const string FlagsKey = "flags";
    private const string NotFlagsKey = "notFlags";

    /// <summary>The widest range per number key.</summary>
    public IReadOnlyDictionary<string, IntRange> Ranges { get; init; } = new Dictionary<string, IntRange> { [BriefingCondition.DifficultyKey] = new(1, 10) };

    /// <summary>The factions whose standing can be asked for.</summary>
    public IReadOnlyCollection<string> Factions { get; init; } = [];

    /// <summary>The flags that can be asked for; null when there are none in this file.</summary>
    public IReadOnlyCollection<string>? Flags { get; init; }

    /// <summary>What an unknown value is reported with, before the value.</summary>
    public string Unknown { get; init; } = "no contract has";

    /// <summary>The number key of the standing with <paramref name="factionId" />.</summary>
    public static string Standing(string factionId) => $"{StandingKey}.{factionId}";

    /// <summary>The conditions of <paramref name="when" />; their problems are added to <paramref name="problems" />.</summary>
    public FactCondition Read(IEnumerable<KeyValuePair<string, JToken>>? when, List<string> problems)
    {
        var values = new Dictionary<string, IReadOnlyList<string>>();
        var ranges = new Dictionary<string, IntRange>();
        IReadOnlyList<string> flags = [], notFlags = [];
        foreach (var condition in when ?? [])
        {
            if (Ranges.TryGetValue(condition.Key, out var widest))
                AddRange(condition.Key, condition.Value, widest);
            else if (condition.Key == StandingKey && Factions.Count > 0)
                AddStanding(condition.Value);
            else if (Flags != null && condition.Key is FlagsKey or NotFlagsKey)
            {
                var named = ReadFlags(condition);
                (flags, notFlags) = condition.Key == FlagsKey ? (named, notFlags) : (flags, named);
            }
            else if (!Values.TryGetValue(condition.Key, out var allowed))
                problems.Add($"unknown condition '{condition.Key}'");
            else if (Strings(condition.Value) is not { } list)
                problems.Add($"condition '{condition.Key}' must be a text or a list of texts");
            else
            {
                problems.AddRange(list.Where(v => allowed?.Contains(v) == false).Select(v => $"condition '{condition.Key}': {Unknown} '{v}'"));
                values[condition.Key] = list;
            }
        }

        return new FactCondition(values) { Ranges = ranges, Flags = flags, NotFlags = notFlags };

        void AddRange(string key, JToken token, IntRange widest)
        {
            if (Range(token, widest) is { } range)
                ranges[key] = range;
            else
                problems.Add($"condition '{key}' must be {{ \"min\": n, \"max\": n }} within {widest.Min} to {widest.Max}, either one optional");
        }

        void AddStanding(JToken token)
        {
            if (token is not JObject factions || !factions.HasValues)
            {
                problems.Add($"condition '{StandingKey}' must have a range for a faction");
                return;
            }

            foreach (var faction in factions.Properties())
            {
                if (Factions.Contains(faction.Name))
                    AddRange(Standing(faction.Name), faction.Value, new IntRange(-100, 100));
                else
                    problems.Add($"condition '{StandingKey}': there is no faction '{faction.Name}'");
            }
        }

        IReadOnlyList<string> ReadFlags(KeyValuePair<string, JToken> condition)
        {
            if (Strings(condition.Value) is not { } named)
            {
                problems.Add($"condition '{condition.Key}' must be a flag or a list of flags");
                return [];
            }

            problems.AddRange(named.Where(flag => !Flags!.Contains(flag)).Select(flag => $"condition '{condition.Key}': the flag '{flag}' isn't declared"));
            return named;
        }
    }

    private static IReadOnlyList<string>? Strings(JToken token) => token.Type switch
    {
        JTokenType.String => [token.Value<string>()!],
        JTokenType.Array when token.Children().All(t => t.Type == JTokenType.String) && token.HasValues =>
            token.Values<string>().Select(s => s!).ToList(),
        _ => null
    };

    private static IntRange? Range(JToken token, IntRange widest)
    {
        if (token is not JObject range || !range.Properties().All(p => p.Name is "min" or "max" && p.Value.Type == JTokenType.Integer))
            return null;
        var result = new IntRange(range.Value<int?>("min") ?? widest.Min, range.Value<int?>("max") ?? widest.Max);
        return result.Min >= widest.Min && result.Max <= widest.Max && result.Min <= result.Max ? result : null;
    }
}
