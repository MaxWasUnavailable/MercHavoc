using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Worlds;

namespace MercHavoc.Core.Encounters;

/// <summary>A stored <see cref="EncounterState" />.</summary>
public sealed class EncountersDocument
{
    /// <summary>The flags that were set, with their days.</summary>
    public Dictionary<string, int> Flags { get; set; } = [];

    /// <summary>The day each encounter was last met.</summary>
    public Dictionary<string, int> Met { get; set; } = [];

    /// <summary>The one waiting for a choice, or null.</summary>
    public WaitingEncounterDocument? Waiting { get; set; }

    /// <summary>The last one answered, or null.</summary>
    public AnsweredEncounterDocument? Last { get; set; }

    /// <summary>What encounters did to fronts, oldest first.</summary>
    public List<EncounterFrontDocument> Fronts { get; set; } = [];

    /// <summary>The document that stores <paramref name="state" />.</summary>
    public static EncountersDocument From(EncounterState state) => new()
    {
        Flags = state.Flags.ToDictionary(flag => flag.Key, flag => flag.Value),
        Met = state.Met.ToDictionary(met => met.Key, met => met.Value),
        Waiting = state.Waiting is { } waiting
            ? new WaitingEncounterDocument { Id = waiting.Id, Day = waiting.Day.Day, Moment = waiting.Moment, Text = waiting.Text }
            : null,
        Last = state.Last is { } last
            ? new AnsweredEncounterDocument { Key = last.Key, Id = last.Id, Title = last.Title, Day = last.Day.Day, Text = last.Text, Changes = last.Changes.ToList() }
            : null,
        Fronts = state.Fronts.Select(front => new EncounterFrontDocument { Key = front.Key, Day = front.Day.Day, Move = front.Move }).ToList()
    };

    /// <summary>The stored state.</summary>
    public EncounterState ToState() => new()
    {
        Flags = Flags,
        Met = Met,
        Waiting = Waiting == null ? null : new WaitingEncounter(Waiting.Id, new CalendarDate(Waiting.Day), Waiting.Moment, Waiting.Text),
        Last = Last == null ? null : new AnsweredEncounter(Last.Key, Last.Id, Last.Title, new CalendarDate(Last.Day), Last.Text, Last.Changes),
        Fronts = Fronts.Where(front => front.Move != null).Select(front => new EncounterFront(front.Key, new CalendarDate(front.Day), front.Move!)).ToList()
    };
}

/// <summary>A stored <see cref="WaitingEncounter" />.</summary>
public sealed class WaitingEncounterDocument
{
    /// <summary>The encounter's id.</summary>
    public string Id { get; set; } = "";

    /// <summary>The day it came up.</summary>
    public int Day { get; set; }

    /// <summary>What the outfit was doing.</summary>
    public EncounterMoment Moment { get; set; }

    /// <summary>Its text.</summary>
    public string Text { get; set; } = "";
}

/// <summary>A stored <see cref="AnsweredEncounter" />.</summary>
public sealed class AnsweredEncounterDocument
{
    /// <summary>What tells it apart.</summary>
    public string Key { get; set; } = "";

    /// <summary>The encounter's id.</summary>
    public string Id { get; set; } = "";

    /// <summary>Its title.</summary>
    public string Title { get; set; } = "";

    /// <summary>The day it came up.</summary>
    public int Day { get; set; }

    /// <summary>What happened.</summary>
    public string Text { get; set; } = "";

    /// <summary>What changed.</summary>
    public List<EncounterChange> Changes { get; set; } = [];
}

/// <summary>A stored <see cref="EncounterFront" />.</summary>
public sealed class EncounterFrontDocument
{
    /// <summary>The encounter's key.</summary>
    public string Key { get; set; } = "";

    /// <summary>The day it came up.</summary>
    public int Day { get; set; }

    /// <summary>How the front moved.</summary>
    public FrontMove? Move { get; set; }
}
