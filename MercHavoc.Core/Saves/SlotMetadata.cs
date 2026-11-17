using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Saves;

/// <summary>
///     The title screen's view of an outfit slot, stored as <c>slot.json</c> in the slot's folder. Other schema versions
///     aren't read.
/// </summary>
public sealed class SlotMetadata
{
    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>The outfit's display name.</summary>
    public string Name { get; set; } = "";

    /// <summary>Id of the starting scenario the outfit was founded with; null when the slot's metadata couldn't be read.</summary>
    public string? ScenarioId { get; set; }

    /// <summary>When the slot was created (UTC).</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>When the slot was last entered (UTC).</summary>
    public DateTime LastPlayedUtc { get; set; }

    /// <summary>Reads the metadata from the JSON of a <c>slot.json</c>; null for a schema version this build doesn't read.</summary>
    /// <exception cref="JsonException">The JSON isn't a metadata document.</exception>
    public static SlotMetadata? Read(string json)
    {
        if (JToken.Parse(json) is not JObject document)
            throw new JsonException("The document isn't a JSON object");

        return document.Value<int?>(nameof(SchemaVersion)) == CurrentSchemaVersion ? document.ToObject<SlotMetadata>() : null;
    }
}
