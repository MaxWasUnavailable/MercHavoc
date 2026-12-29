using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Worlds;

/// <summary>
///     An outfit's trip to its accepted contract. The outfit's calendar tells how far it has got: every day that passes after
///     <paramref name="Departed" /> is a day on the way, and once it is there the contract waits. So a trip is the same after
///     a reload, on whatever day it is.
/// </summary>
/// <param name="ContractId">The id of the contract it leads to.</param>
/// <param name="Site">Where the contract is played.</param>
/// <param name="Way">The way there, from the stand of the sector it began in to the place of the contract's map.</param>
/// <param name="Departed">The day it began.</param>
public sealed record Journey(string ContractId, SectorPlace Site, Way Way, CalendarDate Departed)
{
    /// <summary>The days it stood still on the way, oldest first.</summary>
    public IReadOnlyList<Delay> Delays { get; init; } = [];

    /// <summary>The day it arrives.</summary>
    public CalendarDate Arrives => DayAfter(Way.Days);

    /// <summary>The day on which <paramref name="days" /> of the way are travelled, with the delays before that.</summary>
    public CalendarDate DayAfter(int days) =>
        Delays.Aggregate(Departed.AddDays(days), (day, delay) => day.Day > delay.From.Day ? day.AddDays(delay.Days) : day);

    /// <summary>The trip standing still for <paramref name="days" /> more days from the end of <paramref name="today" /> on.</summary>
    public Journey DelayedBy(int days, CalendarDate today) => this with { Delays = Delays.Append(new Delay(today, days)).ToList() };

    /// <summary>The trip from <paramref name="from" /> to <paramref name="contract" />, begun on <paramref name="today" />; null when its map has no place.</summary>
    public static Journey? To(World world, Sector from, Contract contract, CalendarDate today) =>
        Along(world, from, contract.Id, contract.Map, contract.Layout, today);

    /// <summary>The days travelled up to <paramref name="today" />.</summary>
    public int Travelled(CalendarDate today) => Math.Min(Way.Days, Math.Max(0,
        today.Day - Departed.Day - Delays.Sum(delay => Math.Min(delay.Days, Math.Max(0, today.Day - delay.From.Day)))));

    /// <summary>The days travelled up to <paramref name="today" /> and <paramref name="part" /> (from 0 to 1) of the next day; no more on a day it stands still.</summary>
    public double Progress(CalendarDate today, double part)
    {
        var travelled = Travelled(today);
        return travelled + part * (Travelled(today.AddDays(1)) - travelled);
    }

    /// <summary>The days until it arrives, those it stands still among them; 0 once it has.</summary>
    public int DaysLeft(CalendarDate today) => Math.Max(0, Arrives.Day - today.Day);

    /// <summary>The days it has taken up to <paramref name="today" />, those it stood still among them.</summary>
    public int DaysOut(CalendarDate today) => Math.Min(today.Day, Arrives.Day) - Departed.Day;

    /// <summary>The days it takes in all, those it stands still among them.</summary>
    public int DaysInAll => Arrives.Day - Departed.Day;

    /// <summary>True once the outfit is at the contract's place.</summary>
    public bool HasArrived(CalendarDate today) => DaysLeft(today) == 0;

    /// <summary>The sector the outfit is in on <paramref name="today" />: the last one it reached.</summary>
    public Sector SectorOn(CalendarDate today) => Way.SectorAt(Travelled(today));

    /// <summary>
    ///     Why the trip stops after <paramref name="day" />, one day of <paramref name="company" /> on the way, or
    ///     <see cref="TravelStop.None" /> when it goes on. Everything that interrupts a trip is decided here.
    ///     <paramref name="encounter" /> is true when one came up that day.
    /// </summary>
    public TravelStop StopAfter(CalendarAdvance day, Company company, bool encounter = false) =>
        day.WentBankrupt ? TravelStop.OutfitEnded
        : encounter ? TravelStop.Encounter
        : HasArrived(day.To) ? TravelStop.Arrived
        : day.Completed.Count > 0 && company.AwaitingRepair.Any() ? TravelStop.JobDone
        : TravelStop.None;

    internal static Journey? Along(World world, Sector from, string contractId, string map, string? layout, CalendarDate departed) =>
        world.SectorOf(map, layout) is { } to && world.PlaceOf(map, layout) is { } place
            ? new Journey(contractId, place, world.Way(from, to, place.At), departed)
            : null;
}

/// <summary>Days a trip stands still.</summary>
/// <param name="From">The day after which it does.</param>
/// <param name="Days">How many.</param>
public sealed record Delay(CalendarDate From, int Days);

/// <summary>Why a trip stops after a day.</summary>
public enum TravelStop
{
    /// <summary>It goes on.</summary>
    None,

    /// <summary>An encounter waits for a choice.</summary>
    Encounter,

    /// <summary>The outfit is at the contract's place.</summary>
    Arrived,

    /// <summary>A repair or refit is done while another unit waits for one.</summary>
    JobDone,

    /// <summary>The outfit couldn't pay its upkeep.</summary>
    OutfitEnded
}
