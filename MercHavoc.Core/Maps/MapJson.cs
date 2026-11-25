using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Maps;

/// <summary>
///     Reads the JSON of map content: unknown fields, fields given twice, nulls and numbers no map has are errors, and a point is
///     <c>[x, y]</c>.
/// </summary>
internal static class MapJson
{
    // Beyond any size, place or angle of a map.
    private const double LargestNumber = 10000;

    private static readonly JsonLoadSettings Loading = new() { CommentHandling = CommentHandling.Ignore, DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error };

    private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
    {
        MissingMemberHandling = MissingMemberHandling.Error, Converters = { new PointConverter(), new WholeNumberConverter() }
    });

    /// <summary>The <typeparamref name="T" /> in <paramref name="json" />, or null with the problem added to <paramref name="errors" />.</summary>
    public static T? Read<T>(string json, ICollection<string> errors) where T : class
    {
        try
        {
            var file = JObject.Parse(json, Loading);
            if (file.Descendants().FirstOrDefault(t => t.Type == JTokenType.Null) is { } empty)
                errors.Add($"'{empty.Path}' is null");
            else if (file.Descendants().FirstOrDefault(t => t.Type is JTokenType.Integer or JTokenType.Float && !(Math.Abs((double)t) <= LargestNumber)) is { } number)
                errors.Add($"'{number.Path}' is out of range");
            else
                return file.ToObject<T>(Serializer);
        }
        catch (Exception e) when (e is JsonException or OverflowException)
        {
            errors.Add(e.Message);
        }

        return null;
    }

    private sealed class PointConverter : JsonConverter<Vector2>
    {
        public override Vector2 ReadJson(JsonReader reader, Type objectType, Vector2 existingValue, bool hasExistingValue, JsonSerializer serializer) =>
            JToken.Load(reader) is JArray { Count: 2 } point && point.All(c => c.Type is JTokenType.Integer or JTokenType.Float)
                ? new Vector2((float)point[0], (float)point[1])
                : throw new JsonSerializationException($"'{reader.Path}' must be a point [x, y]");

        public override void WriteJson(JsonWriter writer, Vector2 value, JsonSerializer serializer) => throw new NotSupportedException();
    }

    // Takes whole numbers only, where reading from a token rounds.
    private sealed class WholeNumberConverter : JsonConverter<int>
    {
        public override int ReadJson(JsonReader reader, Type objectType, int existingValue, bool hasExistingValue, JsonSerializer serializer) =>
            reader.TokenType == JsonToken.Integer
                ? Convert.ToInt32(reader.Value)
                : throw new JsonSerializationException($"'{reader.Path}' must be a whole number");

        public override void WriteJson(JsonWriter writer, int value, JsonSerializer serializer) => throw new NotSupportedException();
    }
}
