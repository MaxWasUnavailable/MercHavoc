using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Worlds;

/// <summary>Where an outfit is on the strategic map.</summary>
/// <param name="Base">The sector it stands in, or on a trip the one it set out from.</param>
/// <param name="Journey">Its trip to the accepted contract, or null without one.</param>
public sealed record Whereabouts(Sector Base, Journey? Journey = null)
{
    /// <summary>The sector it is in on <paramref name="today" />.</summary>
    public Sector SectorOn(CalendarDate today) => Journey?.SectorOn(today) ?? Base;

    /// <summary>True when it is on a leg over water on <paramref name="today" />, away from both shores (<see cref="Way.IsOnWater" />).</summary>
    public bool IsOnWater(CalendarDate today) => Journey is { } journey && journey.Way.IsOnWater(journey.Travelled(today));

    /// <summary>What it does on <paramref name="today" />, as encounters see it.</summary>
    public EncounterMoment MomentOn(CalendarDate today) =>
        Journey is not { } journey || today.Day > journey.Arrives.Day || journey.Way.Days == 0 ? EncounterMoment.Waiting
        : today == journey.Arrives ? EncounterMoment.Arrival
        : EncounterMoment.Travel;

    /// <summary>Where it is once <paramref name="answered" /> is: its delay of the trip counts from today.</summary>
    public Whereabouts With(AnsweredEncounter answered) =>
        Journey != null && answered.Changes.FirstOrDefault(change => change.Kind == EncounterChangeKind.Delay) is { } delay
            ? this with { Journey = Journey.DelayedBy(delay.Amount, answered.Day) }
            : this;

    /// <summary>
    ///     Where it is by <paramref name="book" />, whose accepted contract decides on the trip: a contract accepted without
    ///     one is set out for on <paramref name="today" />, and the trip to a settled one ended where the outfit was that day.
    ///     Unchanged when both agree. It brings the outfit's place up to the contracts after every change of theirs, and after
    ///     a crash between the two documents.
    /// </summary>
    public Whereabouts Following(ContractBook book, World world, CalendarDate today)
    {
        if (Journey?.ContractId == book.Accepted?.Id)
            return this;

        var ended = book.History.LastOrDefault(record => record.ContractId == Journey?.ContractId)?.Date ?? today;
        var here = SectorOn(ended);
        return new Whereabouts(here, book.Accepted == null ? null : Journey.To(world, here, book.Accepted, today));
    }
}
