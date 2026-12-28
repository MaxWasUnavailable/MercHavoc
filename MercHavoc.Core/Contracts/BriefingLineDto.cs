using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>A briefing line as content files write it: its text alone, or an object with its <c>text</c> and <c>when</c>.</summary>
[JsonConverter(typeof(Converter))]
internal sealed class BriefingLineDto
{
    public string? Text { get; set; }
    public Dictionary<string, JToken>? When { get; set; }

    /// <summary>
    ///     The line, whose text can use <paramref name="placeholders" /> and whose conditions the values of
    ///     <paramref name="known" /> (<see cref="BriefingCondition.Known(ContractContent)" />); null, with the problems added
    ///     to <paramref name="errors" />, if it has any. Its forms can agree with <paramref name="agreeing" /> (default
    ///     <see cref="BriefingText.Agreeing" />).
    /// </summary>
    public BriefingLine? ToLine(IReadOnlyDictionary<string, HashSet<string>?> known, IReadOnlyCollection<string> placeholders, List<string> errors,
        IReadOnlyCollection<string>? agreeing = null)
    {
        var problems = new List<string>();
        if (Text == null)
            problems.Add("text is required");
        else
            problems.AddRange(BriefingText.Problems(Text, placeholders, agreeing));

        var when = Condition(When, known, problems);
        errors.AddRange(problems);
        return problems.Count > 0 ? null : new BriefingLine(when, Text!);
    }

    /// <summary>The conditions of <paramref name="when" /> on the values of <paramref name="known" />; their problems are added to <paramref name="problems" />.</summary>
    internal static BriefingCondition Condition(Dictionary<string, JToken>? when, IReadOnlyDictionary<string, HashSet<string>?> known, List<string> problems)
    {
        var values = new Dictionary<string, IReadOnlyList<string>>();
        IntRange? difficulty = null;
        foreach (var condition in when ?? [])
        {
            if (condition.Key == BriefingCondition.DifficultyKey)
                difficulty = Difficulty(condition.Value, problems);
            else if (!known.TryGetValue(condition.Key, out var allowed))
                problems.Add($"unknown condition '{condition.Key}'");
            else if (Strings(condition.Value) is not { } list)
                problems.Add($"condition '{condition.Key}' must be a text or a list of texts");
            else
            {
                problems.AddRange(list.Where(v => allowed?.Contains(v) == false).Select(v => $"condition '{condition.Key}': no contract has '{v}'"));
                values[condition.Key] = list;
            }
        }

        return new BriefingCondition(values, difficulty);
    }

    private static IReadOnlyList<string>? Strings(JToken token) => token.Type switch
    {
        JTokenType.String => [token.Value<string>()!],
        JTokenType.Array when token.Children().All(t => t.Type == JTokenType.String) && token.HasValues =>
            token.Values<string>().Select(s => s!).ToList(),
        _ => null
    };

    private static IntRange? Difficulty(JToken token, List<string> errors)
    {
        if (token is JObject range && range.Properties().All(p => p.Name is "min" or "max" && p.Value.Type == JTokenType.Integer))
        {
            var result = new IntRange(range.Value<int?>("min") ?? 1, range.Value<int?>("max") ?? 10);
            if (result.Min >= 1 && result.Max <= 10 && result.Min <= result.Max)
                return result;
        }

        errors.Add("condition 'difficulty' must be { \"min\": n, \"max\": n } within 1 to 10, either one optional");
        return null;
    }

    private sealed class Converter : JsonConverter<BriefingLineDto>
    {
        public override bool CanWrite => false;

        public override BriefingLineDto? ReadJson(JsonReader reader, Type objectType, BriefingLineDto? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.String)
                return new BriefingLineDto { Text = (string)reader.Value! };
            if (reader.TokenType != JsonToken.StartObject)
                throw new JsonSerializationException($"A briefing line must be a text or an object with one. Path '{reader.Path}'.");
            var line = new BriefingLineDto();
            serializer.Populate(reader, line);
            return line;
        }

        public override void WriteJson(JsonWriter writer, BriefingLineDto? value, JsonSerializer serializer) => throw new NotSupportedException();
    }
}
