using System;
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
    /// <summary>The day it arrives.</summary>
    public CalendarDate Arrives => Departed.AddDays(Way.Days);

    /// <summary>The trip from <paramref name="from" /> to <paramref name="contract" />, begun on <paramref name="today" />; null when its map has no place.</summary>
    public static Journey? To(World world, Sector from, Contract contract, CalendarDate today) =>
        Along(world, from, contract.Id, contract.Map, contract.Layout, today);

    /// <summary>The days travelled up to <paramref name="today" />.</summary>
    public int Travelled(CalendarDate today) => Math.Min(Way.Days, Math.Max(0, today.Day - Departed.Day));

    /// <summary>The days still to go on <paramref name="today" />; 0 once it has arrived.</summary>
    public int DaysLeft(CalendarDate today) => Way.Days - Travelled(today);

    /// <summary>True once the outfit is at the contract's place.</summary>
    public bool HasArrived(CalendarDate today) => DaysLeft(today) == 0;

    /// <summary>The sector the outfit is in on <paramref name="today" />: the last one it reached.</summary>
    public Sector SectorOn(CalendarDate today) => Way.SectorAt(Travelled(today));

    /// <summary>
    ///     Why the trip stops after <paramref name="day" />, one day of <paramref name="company" /> on the way, or
    ///     <see cref="TravelStop.None" /> when it goes on. Everything that interrupts a trip is decided here.
    /// </summary>
    public TravelStop StopAfter(CalendarAdvance day, Company company) =>
        day.WentBankrupt ? TravelStop.OutfitEnded
        : HasArrived(day.To) ? TravelStop.Arrived
        : day.Completed.Count > 0 && company.AwaitingRepair.Any() ? TravelStop.JobDone
        : TravelStop.None;

    internal static Journey? Along(World world, Sector from, string contractId, string map, string? layout, CalendarDate departed) =>
        world.SectorOf(map, layout) is { } to && world.PlaceOf(map, layout) is { } place
            ? new Journey(contractId, place, world.Way(from, to, place.At), departed)
            : null;
}

/// <summary>Why a trip stops after a day.</summary>
public enum TravelStop
{
    /// <summary>It goes on.</summary>
    None,

    /// <summary>The outfit is at the contract's place.</summary>
    Arrived,

    /// <summary>A repair or refit is done while another unit waits for one.</summary>
    JobDone,

    /// <summary>The outfit couldn't pay its upkeep.</summary>
    OutfitEnded
}
