using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Squads;

/// <summary>Why a squad document couldn't be read.</summary>
public enum SquadReadFailure
{
    /// <summary>It was read.</summary>
    None,

    /// <summary>The slot has no squad document.</summary>
    Missing,

    /// <summary>The document isn't valid JSON or doesn't describe a squad.</summary>
    Malformed,

    /// <summary>The document has a schema version this build doesn't read.</summary>
    UnsupportedVersion
}

/// <summary>The result of reading a squad document.</summary>
/// <param name="Squad">The squad, or null if it couldn't be read.</param>
/// <param name="Failure">Why it couldn't be read.</param>
/// <param name="Detail">What went wrong, for the log; empty on success.</param>
public sealed record SquadRead(Squad? Squad, SquadReadFailure Failure, string Detail);

/// <summary>The squad an outfit remembers (<see cref="Squad" />), as stored in <see cref="FileName" /> in the slot's folder.</summary>
public sealed class SquadDocument
{
    /// <summary>The document's file name in a slot.</summary>
    public const string FileName = "Squad.json";

    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 3;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>The id of the main unit, or null.</summary>
    public int? Main { get; set; }

    /// <summary>The id of the unit in the main unit's place while that can't deploy, or null for none; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? StandIn { get; set; }

    /// <summary>The unit id in each squadmate's slot, null for an empty one.</summary>
    public List<int?> Squadmates { get; set; } = [];

    /// <summary>The ids of the squadmates' pilots by unit id, or null for a squad without pilots; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public Dictionary<int, int>? Pilots { get; set; }

    /// <summary>The document that stores <paramref name="squad" />.</summary>
    public static SquadDocument From(Squad squad) => new()
    {
        Main = squad.Main,
        StandIn = squad.StandIn,
        Squadmates = squad.Slots.ToList(),
        Pilots = squad.Pilots.Count == 0 ? null : squad.Pilots.ToDictionary(seat => seat.Key, seat => seat.Value)
    };

    /// <summary>Reads a squad from the JSON of a squad document; null JSON means missing.</summary>
    public static SquadRead Read(string? json)
    {
        if (json == null)
            return new SquadRead(null, SquadReadFailure.Missing, $"There is no {FileName}");

        try
        {
            if (JToken.Parse(json) is not JObject document)
                return new SquadRead(null, SquadReadFailure.Malformed, "The document isn't a JSON object");

            var version = document.Value<int?>(nameof(SchemaVersion)) ?? 0;
            if (version != CurrentSchemaVersion)
                return new SquadRead(null, SquadReadFailure.UnsupportedVersion,
                    $"The document has schema version {version}; this build reads version {CurrentSchemaVersion}");

            var stored = document.ToObject<SquadDocument>()!;
            return new SquadRead(new Squad(stored.Main, stored.Squadmates, stored.Pilots, stored.StandIn), SquadReadFailure.None, "");
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidCastException or FormatException)
        {
            return new SquadRead(null, SquadReadFailure.Malformed, e.Message);
        }
    }
}
