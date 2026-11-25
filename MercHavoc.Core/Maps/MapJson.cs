using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Maps;

/// <summary>Reads the JSON of map content: unknown fields and nulls are errors, and a point is <c>[x, y]</c>.</summary>
internal static class MapJson
{
    private static readonly JsonSerializer Serializer =
        JsonSerializer.Create(new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error, Converters = { new PointConverter() } });

    /// <summary>The <typeparamref name="T" /> in <paramref name="json" />, or null with the problem added to <paramref name="errors" />.</summary>
    public static T? Read<T>(string json, ICollection<string> errors) where T : class
    {
        try
        {
            var file = JObject.Parse(json, new JsonLoadSettings { CommentHandling = CommentHandling.Ignore });
            if (file.Descendants().FirstOrDefault(t => t.Type == JTokenType.Null) is { } empty)
                errors.Add($"'{empty.Path}' is null");
            else
                return file.ToObject<T>(Serializer);
        }
        catch (JsonException e)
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
}
