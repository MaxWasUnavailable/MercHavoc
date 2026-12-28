using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Worlds;

/// <summary>The result of reading a world document.</summary>
/// <param name="Sector">The sector the outfit stands in: the stored one, or the world's start when there is no document or it can't be used.</param>
/// <param name="Problem">Why the document can't be used, for the log; null when it can or there is none.</param>
public sealed record WorldRead(Sector Sector, string? Problem);

/// <summary>
///     Where an outfit is on the strategic map, as stored in <see cref="FileName" /> in the slot's folder: the sector it
///     stands in. A slot without it stands in the world's start.
/// </summary>
public sealed class WorldDocument
{
    /// <summary>The document's file name in a slot.</summary>
    public const string FileName = "World.json";

    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>The id of the sector the outfit stands in.</summary>
    public string Sector { get; set; } = "";

    /// <summary>The document of an outfit that stands in <paramref name="sector" />.</summary>
    public static WorldDocument From(Sector sector) => new() { Sector = sector.Id };

    /// <summary>Reads where an outfit is in <paramref name="world" /> from the JSON of a world document; null JSON means there is none.</summary>
    public static WorldRead Read(string? json, World world)
    {
        if (json == null)
            return new WorldRead(world.Start, null);

        try
        {
            if (JToken.Parse(json) is not JObject document)
                return new WorldRead(world.Start, "The document isn't a JSON object");

            var version = document.Value<int?>(nameof(SchemaVersion)) ?? 0;
            if (version != CurrentSchemaVersion)
                return new WorldRead(world.Start, $"The document has schema version {version}; this build reads version {CurrentSchemaVersion}");

            var stored = document.ToObject<WorldDocument>()!;
            return world.Sector(stored.Sector) is { } sector
                ? new WorldRead(sector, null)
                : new WorldRead(world.Start, $"There is no sector '{stored.Sector}'");
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidCastException or FormatException)
        {
            return new WorldRead(world.Start, e.Message);
        }
    }
}
