using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Comms;

/// <summary>An inclusive range of whole numbers, open at a bound that is null.</summary>
public sealed record CommsRange(int? Min, int? Max)
{
    private static readonly Regex Syntax = new(@"^(?:(?<only>[0-9]{1,6})|(?<min>[0-9]{1,6})\+|-(?<max>[0-9]{1,6})|(?<min>[0-9]{1,6})-(?<max>[0-9]{1,6}))\z");

    /// <summary>The range written as <paramref name="text" />: <c>5</c>, <c>6+</c>, <c>-4</c> or <c>1-4</c>; null if it is none of them.</summary>
    public static CommsRange? Parse(string text)
    {
        if (Syntax.Match(text) is not { Success: true } match)
            return null;
        var only = Number(match.Groups["only"]);
        var range = new CommsRange(only ?? Number(match.Groups["min"]), only ?? Number(match.Groups["max"]));
        return range.Min > range.Max ? null : range;
    }

    /// <summary>True if <paramref name="value" /> is in it.</summary>
    public bool Contains(int value) => !(value < Min) && !(value > Max);

    /// <summary>The range as written: <c>5</c>, <c>6+</c>, <c>-4</c> or <c>1-4</c>.</summary>
    public override string ToString() => Min == Max ? $"{Min}" : Max == null ? $"{Min}+" : $"{Min}-{Max}";

    private static int? Number(Group group) => group.Success ? int.Parse(group.Value, CultureInfo.InvariantCulture) : null;
}

/// <summary>When a comms line applies: every key must match, with any of its values.</summary>
/// <param name="Words">The keys matched against words: a briefing's and <see cref="CommsSituation.Facts" />' own.</param>
/// <param name="Numbers">The ranges per key of <see cref="NumberKeys" />.</param>
public sealed record CommsCondition(BriefingCondition Words, IReadOnlyDictionary<string, IReadOnlyList<CommsRange>> Numbers)
{
    /// <summary>The condition of a line that always applies.</summary>
    public static readonly CommsCondition Any =
        new(new BriefingCondition(new Dictionary<string, IReadOnlyList<string>>(), null), new Dictionary<string, IReadOnlyList<CommsRange>>());

    /// <summary>The keys matched against numbers.</summary>
    public static readonly IReadOnlyList<string> NumberKeys = [BriefingCondition.DifficultyKey, "hull", "squad", "time"];

    /// <summary>The number of keys.</summary>
    public int Count => Words.Count + Numbers.Count;

    /// <summary>The condition as written in a heading; <c>any</c> without keys.</summary>
    public override string ToString() => Count == 0
        ? "any"
        : string.Join("; ", Words.Values.Select(c => $"{c.Key}: {string.Join(" | ", c.Value)}").Concat(Numbers.Select(c => $"{c.Key}: {string.Join(" | ", c.Value)}")));

    /// <summary>True if <paramref name="situation" /> meets every condition; a key it has no value for isn't met.</summary>
    public bool Matches(CommsSituation situation)
    {
        var numbers = situation.Numbers();
        return Words.Matches(situation.Facts(), situation.Contract.Difficulty) &&
               Numbers.All(c => numbers[c.Key] is { } value && c.Value.Any(range => range.Contains(value)));
    }
}
