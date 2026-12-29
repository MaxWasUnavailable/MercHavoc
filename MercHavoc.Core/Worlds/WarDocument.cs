using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Worlds;

/// <summary>The result of reading a war document.</summary>
/// <param name="War">The war: the stored one, or the one of the founding day when there is no document or it can't be used.</param>
/// <param name="News">Its news; none yet for the war of the founding day.</param>
/// <param name="Problem">Why the document can't be used, for the log; null when it can or there is none.</param>
/// <param name="Untold">What the news has yet to be told: the founding day's fronts for the war of that day, else nothing.</param>
public sealed record WarRead(War War, News News, string? Problem, IReadOnlyList<WarEvent> Untold);

/// <summary>
///     A <see cref="War" /> with its <see cref="Worlds.News" /> as stored in <see cref="FileName" /> in the slot's folder. What it
///     holds of the outfit is in the text of the news.
/// </summary>
public sealed class WarDocument
{
    /// <summary>The document's file name in a slot.</summary>
    public const string FileName = "War.json";

    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>What the weeks are drawn from.</summary>
    public long Seed { get; set; }

    /// <summary>The weeks that have passed.</summary>
    public int Week { get; set; }

    /// <summary>The id of the last contract counted, or null for none.</summary>
    public string? LastContract { get; set; }

    /// <summary>The key of the last encounter counted, or null for none.</summary>
    public string? LastEncounter { get; set; }

    /// <summary>The sectors.</summary>
    public List<WarSectorDocument> Sectors { get; set; } = [];

    /// <summary>The lines of the news, newest first.</summary>
    public List<NewsLineDocument> News { get; set; } = [];

    /// <summary>The lines of the news content each kind of event has had, the last one first (<see cref="Worlds.News.Used" />).</summary>
    public Dictionary<WarEventKind, List<string>> UsedNews { get; set; } = [];

    /// <summary>The document that stores <paramref name="war" /> and its <paramref name="news" />.</summary>
    public static WarDocument From(War war, News news) => new()
    {
        Seed = war.Seed,
        Week = war.Week,
        LastContract = war.LastContract,
        LastEncounter = war.LastEncounter,
        Sectors = war.Sectors.Select(s => new WarSectorDocument
            { Id = s.Sector.Id, Holder = s.Holder.Id, Attacker = s.Contest?.By.Id, Front = s.Contest?.Front, RestUntil = s.RestUntil }).ToList(),
        News = news.Lines.Select(line => new NewsLineDocument { Day = line.Day.Day, Text = line.Text }).ToList(),
        UsedNews = news.Used.ToDictionary(kind => kind.Key, kind => kind.Value.ToList())
    };

    /// <summary>
    ///     Reads a war over <paramref name="world" /> from the JSON of a war document; null JSON means there is none. Without
    ///     one it is the war of the founding day, drawn from <paramref name="foundingSeed" />, without news.
    /// </summary>
    public static WarRead Read(string? json, World world, long foundingSeed)
    {
        WarRead Founded(string? problem) => new(War.New(world, foundingSeed), Worlds.News.None(), problem, War.FoundingEvents(world));
        if (json == null)
            return Founded(null);

        try
        {
            if (JToken.Parse(json) is not JObject document)
                return Founded("The document isn't a JSON object");

            var version = document.Value<int?>(nameof(SchemaVersion)) ?? 0;
            if (version != CurrentSchemaVersion)
                return Founded($"The document has schema version {version}; this build reads version {CurrentSchemaVersion}");

            var stored = document.ToObject<WarDocument>()!;
            if (stored.Week < 0)
                return Founded($"The week is {stored.Week}");
            var states = world.Sectors.Select(sector => ToState(sector, stored.Sectors?.FirstOrDefault(s => s?.Id == sector.Id), world)).ToList();
            return states.IndexOf(null) is var broken && broken >= 0
                ? Founded($"It has no state that '{world.Sectors[broken].Id}' can have")
                : new WarRead(new War(world, stored.Seed, stored.Week, states.Select(s => s!), stored.LastContract, stored.LastEncounter), ToNews(stored), null, []);
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidCastException or FormatException or OverflowException)
        {
            return Founded(e.Message);
        }
    }

    private static News ToNews(WarDocument stored) => new(
        (stored.News ?? []).Where(line => !string.IsNullOrEmpty(line?.Text)).Select(line => new NewsLine(new CalendarDate(line.Day), line.Text)),
        (stored.UsedNews ?? []).ToDictionary(kind => kind.Key, kind => (IReadOnlyList<string>)(kind.Value ?? [])));

    // Null for a state the sector can't have.
    private static SectorState? ToState(Sector sector, WarSectorDocument? stored, World world)
    {
        if (stored == null || world.Holder(stored.Holder) is not { } holder || (sector.Home && holder != sector.Holder))
            return null;
        if (stored.Attacker == null)
            return new SectorState(sector, holder, null, stored.RestUntil);
        return !sector.Home && world.Holder(stored.Attacker) is { } attacker && attacker.IsHostileTo(holder) && stored.Front is > 0 and < SectorContest.Segments
            ? new SectorState(sector, holder, new SectorContest(attacker, stored.Front.Value), stored.RestUntil)
            : null;
    }
}

/// <summary>A stored <see cref="NewsLine" />.</summary>
public sealed class NewsLineDocument
{
    /// <summary>The day it is from.</summary>
    public int Day { get; set; }

    /// <summary>What it says.</summary>
    public string Text { get; set; } = "";
}

/// <summary>A stored <see cref="SectorState" />.</summary>
public sealed class WarSectorDocument
{
    /// <summary>The sector's id.</summary>
    public string Id { get; set; } = "";

    /// <summary>The id of who holds it.</summary>
    public string Holder { get; set; } = "";

    /// <summary>The id of who attacks it, or null for no one.</summary>
    public string? Attacker { get; set; }

    /// <summary>The front's segments in the holder's hands, or null without an attack.</summary>
    public int? Front { get; set; }

    /// <summary>The week from which it can be attacked again.</summary>
    public int RestUntil { get; set; }
}
