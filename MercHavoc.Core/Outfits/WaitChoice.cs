using System;
using System.Linq;
using MercHavoc.Core.Economy;

namespace MercHavoc.Core.Outfits;

/// <summary>How far a wait goes.</summary>
public enum WaitKind
{
    /// <summary>Until the first of the <see cref="Company.Upcoming" /> events.</summary>
    NextEvent,

    /// <summary>One day.</summary>
    OneDay,

    /// <summary>Until the day of the selected event.</summary>
    SelectedEvent
}

/// <summary>
///     The player's choice of a wait: the event they selected, and the wait they still have to confirm as it reaches an
///     upkeep the funds don't cover. Selecting an event lets no time pass.
/// </summary>
public sealed class WaitChoice
{
    /// <summary>The event selected, or null.</summary>
    public TimelineEvent? Selected { get; private set; }

    /// <summary>The wait that would end the outfit and awaits <see cref="Confirm" />, or null.</summary>
    public WaitKind? Asked { get; private set; }

    /// <summary>Selects <paramref name="timelineEvent" />, or nothing if it is selected already, and drops the question.</summary>
    public void Select(TimelineEvent timelineEvent)
    {
        Selected = timelineEvent.Equals(Selected) ? null : timelineEvent;
        Asked = null;
    }

    /// <summary>Drops the question.</summary>
    public void Cancel() => Asked = null;

    /// <summary>Drops the selection and the question.</summary>
    public void Clear()
    {
        Selected = null;
        Asked = null;
    }

    /// <summary>Drops a selected event that is no longer ahead of <paramref name="company" />, and a question that no longer stands.</summary>
    public void Refresh(Company company, UpkeepRates upkeep)
    {
        if (Selected != null && !company.Upcoming(upkeep).Contains(Selected))
            Clear();
        if (Asked is { } kind && company.BankruptingUpkeep(DaysOf(company, kind, upkeep), upkeep) == null)
            Asked = null;
    }

    /// <summary>The day a wait of <paramref name="kind" /> ends on.</summary>
    /// <exception cref="InvalidOperationException">The wait is until the selected event and none is selected.</exception>
    public CalendarDate Until(Company company, WaitKind kind, UpkeepRates upkeep) => kind switch
    {
        WaitKind.NextEvent => company.Upcoming(upkeep)[0].Date,
        WaitKind.OneDay => company.Date.AddDays(1),
        _ => Selected?.Date ?? throw new InvalidOperationException("No event is selected.")
    };

    /// <summary>
    ///     True if an event is selected on a later day than the next event, so waiting for it differs from
    ///     <see cref="WaitKind.NextEvent" />.
    /// </summary>
    public bool IsPastNextEvent(Company company, UpkeepRates upkeep) => Selected != null && Selected.Date != Until(company, WaitKind.NextEvent, upkeep);

    /// <summary>
    ///     The days to let pass for a wait of <paramref name="kind" />, or null if it reaches an upkeep the funds don't
    ///     cover (<see cref="Company.BankruptingUpkeep" />): it is <see cref="Asked" /> about then.
    /// </summary>
    public int? Request(Company company, WaitKind kind, UpkeepRates upkeep)
    {
        var days = DaysOf(company, kind, upkeep);
        Asked = company.BankruptingUpkeep(days, upkeep) == null ? null : kind;
        return Asked == null ? days : null;
    }

    /// <summary>The days to let pass for the wait <see cref="Asked" /> about, which is answered.</summary>
    /// <exception cref="InvalidOperationException">No wait is asked about.</exception>
    public int Confirm(Company company, UpkeepRates upkeep)
    {
        var kind = Asked ?? throw new InvalidOperationException("There is no wait to confirm.");
        Asked = null;
        return DaysOf(company, kind, upkeep);
    }

    private int DaysOf(Company company, WaitKind kind, UpkeepRates upkeep) => Until(company, kind, upkeep).Day - company.Date.Day;
}
