using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace MercHavoc.Core.Factions;

/// <summary>
///     A number that depends on a contract's difficulty: set at one or more difficulties (<paramref name="points" />), on a
///     straight line between two of them, and the nearest one's outside them. In a file it is a number, the same at every
///     difficulty, or an object of numbers by difficulty (<c>{ "1": 1.5, "10": 2 }</c>).
/// </summary>
[JsonConverter(typeof(Converter))]
public sealed class ByDifficulty(IReadOnlyDictionary<int, double> points)
{
    /// <summary>The numbers it is set to, by difficulty.</summary>
    public IReadOnlyDictionary<int, double> Points { get; } = points;

    /// <summary>The same number at every difficulty.</summary>
    public static implicit operator ByDifficulty(double value) => new(new Dictionary<int, double> { [1] = value });

    /// <summary>The number at <paramref name="difficulty" />.</summary>
    public double At(int difficulty)
    {
        var below = Points.Where(p => p.Key <= difficulty).OrderByDescending(p => p.Key).ToList();
        var above = Points.Where(p => p.Key >= difficulty).OrderBy(p => p.Key).ToList();
        if (below.Count == 0)
            return above[0].Value;
        if (above.Count == 0 || above[0].Key == below[0].Key)
            return below[0].Value;
        var (from, to) = (below[0], above[0]);
        return from.Value + (to.Value - from.Value) * (difficulty - from.Key) / (to.Key - from.Key);
    }

    /// <summary>Its numbers as factors by difficulty, such as <c>x1.5 (1), x2 (10)</c>, for logs.</summary>
    public override string ToString() => string.Join(", ", Points.OrderBy(p => p.Key).Select(p => FormattableString.Invariant($"x{p.Value:0.###} ({p.Key})")));

    /// <summary>What is wrong with it as the field <paramref name="name" /> of a file, whose numbers are from <paramref name="min" /> to <paramref name="max" />; null if nothing is.</summary>
    internal string? Problem(string name, double min, double max) =>
        Points.Count == 0 || Points.Keys.Any(difficulty => difficulty is < 1 or > 10)
            ? $"{name} needs a number, or numbers by difficulty from 1 to 10"
            : Points.Values.Any(value => !(value >= min && value <= max))
                ? FormattableString.Invariant($"{name} must be from {min} to {max}")
                : null;

    private sealed class Converter : JsonConverter<ByDifficulty>
    {
        public override bool CanWrite => false;

        public override ByDifficulty? ReadJson(JsonReader reader, Type objectType, ByDifficulty? existingValue, bool hasExistingValue, JsonSerializer serializer) =>
            reader.TokenType switch
            {
                JsonToken.Null => null,
                JsonToken.StartObject => new ByDifficulty(serializer.Deserialize<Dictionary<int, double>>(reader)!),
                _ => serializer.Deserialize<double>(reader)
            };

        public override void WriteJson(JsonWriter writer, ByDifficulty? value, JsonSerializer serializer) => throw new NotSupportedException();
    }
}
