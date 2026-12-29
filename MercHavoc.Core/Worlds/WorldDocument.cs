using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Outfits;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Worlds;

/// <summary>The result of reading a world document.</summary>
/// <param name="Place">Where the outfit is: as stored, or in the world's start when there is no document or it can't be used.</param>
/// <param name="Problem">Why the document can't be used, for the log; null when it can or there is none.</param>
public sealed record WorldRead(Whereabouts Place, string? Problem)
{
    /// <summary>What it keeps of its encounters; nothing when there is no document or it can't be used.</summary>
    public EncounterState Encounters { get; init; } = EncounterState.None;
}

/// <summary>
///     Where an outfit is on the strategic map, as stored in <see cref="FileName" /> in the slot's folder: the sector it
///     stands in, its trip and its encounters. A slot without it stands in the world's start.
/// </summary>
public sealed class WorldDocument
{
    /// <summary>The document's file name in a slot.</summary>
    public const string FileName = "World.json";

    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>The id of the sector the outfit stands in, or on a trip the one it set out from.</summary>
    public string Sector { get; set; } = "";

    /// <summary>The trip to the accepted contract, or null without one.</summary>
    public TripDocument? Trip { get; set; }

    /// <summary>What it keeps of its encounters.</summary>
    public EncountersDocument Encounters { get; set; } = new();

    /// <summary>The document of an outfit at <paramref name="place" /> with <paramref name="encounters" /> (none if left out).</summary>
    public static WorldDocument From(Whereabouts place, EncounterState? encounters = null) => new()
    {
        Sector = place.Base.Id,
        Trip = place.Journey is { } journey
            ? new TripDocument
            {
                ContractId = journey.ContractId, Map = journey.Site.Map, Layout = journey.Site.Layout, DepartedDay = journey.Departed.Day,
                Delays = journey.Delays.Select(delay => new DelayDocument { FromDay = delay.From.Day, Days = delay.Days }).ToList()
            }
            : null,
        Encounters = EncountersDocument.From(encounters ?? EncounterState.None)
    };

    /// <summary>Reads where an outfit is in <paramref name="world" /> from the JSON of a world document; null JSON means there is none.</summary>
    public static WorldRead Read(string? json, World world)
    {
        var start = new Whereabouts(world.Start);
        if (json == null)
            return new WorldRead(start, null);

        try
        {
            if (JToken.Parse(json) is not JObject document)
                return new WorldRead(start, "The document isn't a JSON object");

            var version = document.Value<int?>(nameof(SchemaVersion)) ?? 0;
            if (version != CurrentSchemaVersion)
                return new WorldRead(start, $"The document has schema version {version}; this build reads version {CurrentSchemaVersion}");

            var stored = document.ToObject<WorldDocument>()!;
            if (world.Sector(stored.Sector) is not { } sector)
                return new WorldRead(start, $"There is no sector '{stored.Sector}'");
            var encounters = (stored.Encounters ?? new EncountersDocument()).ToState();
            if (stored.Trip is not { } trip)
                return new WorldRead(new Whereabouts(sector), null) { Encounters = encounters };
            var delays = (trip.Delays ?? []).Select(delay => new Delay(new CalendarDate(delay.FromDay), delay.Days)).ToList();
            return Journey.Along(world, sector, trip.ContractId, trip.Map, trip.Layout, new CalendarDate(trip.DepartedDay)) is { } journey
                ? new WorldRead(new Whereabouts(sector, journey with { Delays = delays }), null) { Encounters = encounters }
                : new WorldRead(new Whereabouts(sector), $"The trip's map '{trip.Layout ?? trip.Map}' has no place") { Encounters = encounters };
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidCastException or FormatException)
        {
            return new WorldRead(start, e.Message);
        }
    }
}

/// <summary>A stored <see cref="Journey" />.</summary>
public sealed class TripDocument
{
    /// <summary>The id of the contract it leads to.</summary>
    public string ContractId { get; set; } = "";

    /// <summary>The map the contract is played on.</summary>
    public string Map { get; set; } = "";

    /// <summary>The hand-made map it is played on, or null.</summary>
    public string? Layout { get; set; }

    /// <summary>The day it began.</summary>
    public int DepartedDay { get; set; }

    /// <summary>The days it stood still, oldest first.</summary>
    public List<DelayDocument> Delays { get; set; } = [];
}

/// <summary>A stored <see cref="Delay" />.</summary>
public sealed class DelayDocument
{
    /// <summary>The day after which it stands still.</summary>
    public int FromDay { get; set; }

    /// <summary>For how many days.</summary>
    public int Days { get; set; }
}
