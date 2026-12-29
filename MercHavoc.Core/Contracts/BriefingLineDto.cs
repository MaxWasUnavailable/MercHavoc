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
        IReadOnlyCollection<string>? agreeing = null) => ToLine(new KnownFacts(known), placeholders, errors, agreeing);

    /// <summary>The line as above, whose conditions can ask for the facts of <paramref name="known" />.</summary>
    public BriefingLine? ToLine(KnownFacts known, IReadOnlyCollection<string> placeholders, List<string> errors, IReadOnlyCollection<string>? agreeing = null)
    {
        var problems = new List<string>();
        if (Text == null)
            problems.Add("text is required");
        else
            problems.AddRange(BriefingText.Problems(Text, placeholders, agreeing));

        var when = known.Read(When, problems);
        errors.AddRange(problems);
        return problems.Count > 0 ? null : new BriefingLine(when, Text!);
    }

    /// <summary>The conditions of <paramref name="when" /> on the values of <paramref name="known" />; their problems are added to <paramref name="problems" />.</summary>
    internal static FactCondition Condition(Dictionary<string, JToken>? when, IReadOnlyDictionary<string, HashSet<string>?> known, List<string> problems) =>
        new KnownFacts(known).Read(when, problems);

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
