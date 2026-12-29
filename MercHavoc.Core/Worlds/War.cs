using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Worlds;

/// <summary>
///     The war over the sectors of a <see cref="Worlds.World" />: who holds each and, where one is contested, who attacks
///     it and how the front stands. It moves once a week, on day 8, 15 and so on (<see cref="PassTo" />), from a sequence of
///     the seed and the week, so weeks that pass at once give what they give one by one. Contracts move fronts at once
///     (<see cref="Push" />), each once.
/// </summary>
public sealed class War
{
    /// <summary>The days between two of its weekly steps.</summary>
    public const int DaysPerWeek = 7;

    private readonly Dictionary<string, SectorState> _states;

    /// <summary>Restores a war from its parts: the last <paramref name="week" /> that has passed and a state for each sector.</summary>
    public War(World world, long seed, int week, IEnumerable<SectorState> states, string? lastContract, string? lastEncounter = null)
    {
        LastEncounter = lastEncounter;
        World = world;
        Seed = seed;
        Week = week;
        _states = states.ToDictionary(s => s.Sector.Id);
        LastContract = lastContract;
    }

    /// <summary>The strategic map it is fought on.</summary>
    public World World { get; }

    /// <summary>What its weeks are drawn from.</summary>
    public long Seed { get; }

    /// <summary>The weeks that have passed since the founding day.</summary>
    public int Week { get; private set; }

    /// <summary>The id of the last contract counted (<see cref="Push" />), or null for none.</summary>
    public string? LastContract { get; private set; }

    /// <summary>The key of the last encounter counted (<see cref="PushEncounter" />), or null for none.</summary>
    public string? LastEncounter { get; private set; }

    /// <summary>The state of every sector, in the order of <see cref="Worlds.World.Sectors" />.</summary>
    public IReadOnlyList<SectorState> Sectors => World.Sectors.Select(Of).ToList();

    /// <summary>The war of <paramref name="world" /> on the founding day.</summary>
    public static War New(World world, long seed) => new(world, seed, 0, world.Sectors.Select(s => new SectorState(s, s.Holder, s.Contest)), null);

    /// <summary>The fronts <paramref name="world" /> has on the founding day, told as opening then.</summary>
    public static IReadOnlyList<WarEvent> FoundingEvents(World world) => world.Sectors.Where(s => s.Contest != null)
        .Select(s => new WarEvent(WarEventKind.Opened, CalendarDate.First, s, s.Holder, s.Contest!.By)).ToList();

    /// <summary>The state of <paramref name="sector" />.</summary>
    public SectorState Of(Sector sector) => _states[sector.Id];

    /// <summary>The state of the sector the map <paramref name="map" /> lies in, or for a hand-made one <paramref name="layout" />; null for a map without a place.</summary>
    public SectorState? Of(string map, string? layout) => World.SectorOf(map, layout) is { } sector ? Of(sector) : null;

    /// <summary>Lets the weeks up to <paramref name="today" /> pass that haven't yet; returns what happened in them, oldest first.</summary>
    public IReadOnlyList<WarEvent> PassTo(CalendarDate today)
    {
        var events = new List<WarEvent>();
        while (Week < (today.Day - 1) / DaysPerWeek)
            PassWeek(events);
        return events;
    }

    /// <summary>
    ///     What a contract for <paramref name="employerId" /> against <paramref name="targetId" /> in <paramref name="sector" />
    ///     does to its front, by whether it was <paramref name="completed" />; null when the sector isn't contested or the
    ///     contract failed. It helps the employer's side, or else the one that fights its target.
    /// </summary>
    public FrontMove? MoveOf(Sector sector, string employerId, string targetId, bool completed = true)
    {
        var state = Of(sector);
        if (!completed || state.Contest is not { } contest)
            return null;

        var side = state.IsHeldBy(employerId) || state.IsAttackedBy(targetId) ? state.Holder
            : state.IsAttackedBy(employerId) || state.IsHeldBy(targetId) ? contest.By
            : null;
        return new FrontMove(sector.Id, side?.Id, side == null ? 0 : World.War.Win);
    }

    /// <summary>
    ///     Counts the contract <paramref name="contractId" /> that ended on <paramref name="today" /> with
    ///     <paramref name="move" /> (null for none), after the weeks up to then have passed; returns what happened. The last
    ///     contract counted isn't counted again.
    /// </summary>
    public IReadOnlyList<WarEvent> Push(CalendarDate today, FrontMove? move, string contractId)
    {
        var events = PassTo(today).ToList();
        if (contractId == LastContract)
            return events;

        LastContract = contractId;
        return Count(today, move, WarEventKind.Contract, contractId, events);
    }

    /// <summary>
    ///     Counts an encounter's <paramref name="front" /> as <see cref="Push" /> does a contract; returns what happened. The
    ///     last one counted isn't counted again.
    /// </summary>
    public IReadOnlyList<WarEvent> PushEncounter(EncounterFront front)
    {
        var events = PassTo(front.Day).ToList();
        if (front.Key == LastEncounter)
            return events;

        LastEncounter = front.Key;
        return Count(front.Day, front.Move, WarEventKind.Encounter, null, events);
    }

    private List<WarEvent> Count(CalendarDate today, FrontMove? move, WarEventKind kind, string? contractId, List<WarEvent> events)
    {
        if (move == null || !_states.TryGetValue(move.Sector, out var state) || state.Contest is not { } contest)
            return events;

        events.Add(new WarEvent(kind, today, state.Sector, state.Holder, contest.By, contractId));
        events.AddRange(Shift(today, move));
        return events;
    }

    /// <summary>
    ///     Moves a front on <paramref name="today" /> by <paramref name="move" />, which does nothing when its side has no
    ///     front in the sector any more; returns what happened.
    /// </summary>
    public IReadOnlyList<WarEvent> Shift(CalendarDate today, FrontMove move)
    {
        var events = new List<WarEvent>();
        if (_states.TryGetValue(move.Sector, out var state) && state.Contest is { } contest && (move.Side == state.Holder.Id || move.Side == contest.By.Id))
            Move(state, move.Side == state.Holder.Id ? move.Segments : -move.Segments, today, events);
        return events;
    }

    /// <summary>Sets the state of a sector, for testing.</summary>
    public void Set(SectorState state) => _states[state.Sector.Id] = state;

    private void PassWeek(ICollection<WarEvent> events)
    {
        Week++;
        var before = events.Count;
        var today = new CalendarDate(1 + Week * DaysPerWeek);
        var random = SeededRandom.From($"{Seed}/war/{Week}");
        var fronts = Sectors.Where(s => s.Contest != null).ToList();
        var held = World.Holders.ToDictionary(h => h.Id, Held);
        foreach (var front in fronts)
        {
            var lean = World.War.Lean * (held[front.Contest!.By.Id] - held[front.Holder.Id]);
            var last = World.War.Moves.Count - 1;
            var segments = random.PickWeighted(Enumerable.Range(0, last + 1).ToList(),
                i => Math.Max(0, World.War.Moves[i] + (i == 0 ? -lean : i == last ? lean : 0))) - WarRules.Farthest;
            Move(front, segments, today, events);
        }

        var open = Sectors.Count(s => s.Contest != null);
        if (open < World.War.MinFronts || (open < World.War.MaxFronts && random.Chance(0.5)))
            Open(random, today, events);
        if (events.Count > before)
            return;

        var calm = random.Pick(Sectors.Where(s => s.Contest == null).ToList());
        events.Add(new WarEvent(WarEventKind.Quiet, today, calm.Sector, calm.Holder, null));
    }

    // Moves a front for the holder, or for the attacker when segments is below 0, and ends it at either end.
    private void Move(SectorState state, int segments, CalendarDate today, ICollection<WarEvent> events)
    {
        var attacker = state.Contest!.By;
        var front = state.Contest.Front + segments;
        if (front is > 0 and < SectorContest.Segments)
        {
            Set(state with { Contest = new SectorContest(attacker, front) });
            return;
        }

        var taken = front <= 0;
        Set(new SectorState(state.Sector, taken ? attacker : state.Holder, null, Week + World.War.Rest));
        events.Add(new WarEvent(taken ? WarEventKind.Taken : WarEventKind.Held, today, state.Sector, state.Holder, attacker));
    }

    // Opens a front in a sector next to one of an enemy's that can attack one more, if there is any: more often the more its
    // holder has and the less the attacker has.
    private void Open(SeededRandom random, CalendarDate today, ICollection<WarEvent> events)
    {
        var free = World.Holders.Where(h => Held(h) + Sectors.Count(s => s.Contest?.By == h) < World.War.Limit).ToList();
        var attacks = Sectors.Where(s => !s.Sector.Home && s.Contest == null && s.RestUntil <= Week)
            .SelectMany(s => World.NextTo(s.Sector).Select(next => Of(next).Holder).Distinct()
                .Where(by => free.Contains(by) && by.IsHostileTo(s.Holder)).Select(by => (State: s, By: by))).ToList();
        if (attacks.Count == 0)
            return;

        var (state, attacker) = random.PickWeighted(attacks, a => 100 * Held(a.State.Holder) * Held(a.State.Holder) / Held(a.By));
        Set(state with { Contest = new SectorContest(attacker, World.War.Opening) });
        events.Add(new WarEvent(WarEventKind.Opened, today, state.Sector, state.Holder, attacker));
    }

    private int Held(Holder holder) => _states.Values.Count(s => s.Holder == holder);
}
