using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Outfits;

/// <summary>
///     Work on a unit with a start and a completion date. The unit is in work until the job completes: it can't deploy
///     or take another job.
/// </summary>
/// <param name="UnitId">The unit the job holds.</param>
/// <param name="Start">The day the job started.</param>
/// <param name="Completes">The day the job completes and the unit is free again.</param>
public abstract record ScheduledJob(int UnitId, CalendarDate Start, CalendarDate Completes);

/// <summary>A refit in work. The unit carries its new loadout from the start; the job only holds it.</summary>
/// <param name="UnitId">The unit refitted.</param>
/// <param name="Start">The day the refit started.</param>
/// <param name="Completes">The day the refit is done.</param>
/// <param name="Change">The items fitted and removed.</param>
public sealed record RefitJob(int UnitId, CalendarDate Start, CalendarDate Completes, LoadoutChange Change)
    : ScheduledJob(UnitId, Start, Completes);

/// <summary>A repair in work. The unit is repaired from the start; the job only holds it.</summary>
/// <param name="UnitId">The unit repaired.</param>
/// <param name="Start">The day the repair started.</param>
/// <param name="Completes">The day the repair is done.</param>
/// <param name="Parts">The sections repaired, and <see cref="RepairQuote.Hull" /> if the hull was.</param>
public sealed record RepairJob(int UnitId, CalendarDate Start, CalendarDate Completes, IReadOnlyList<string> Parts)
    : ScheduledJob(UnitId, Start, Completes);

/// <summary>Something that happens on the outfit's timeline on <paramref name="Date" />.</summary>
public abstract record TimelineEvent(CalendarDate Date);

/// <summary>A job completing.</summary>
public sealed record JobCompletion(ScheduledJob Job) : TimelineEvent(Job.Completes);

/// <summary>
///     Work on the base completing: <paramref name="Entry" /> is fitted in <paramref name="Section" />, or without an entry
///     the damaged section is repaired.
/// </summary>
public sealed record InstallationDone(BaseInstallation Installation, BaseSection Section, BaseEntry? Entry) : TimelineEvent(Installation.Completes);

/// <summary>The next month's upkeep falling due.</summary>
public sealed record UpkeepDue(UpkeepForecast Upkeep) : TimelineEvent(Upkeep.Due);

/// <summary>A month's upkeep that was charged.</summary>
public sealed record UpkeepCharge(LedgerEntry Entry) : TimelineEvent(Entry.Date);

/// <summary>The market's next restock (<see cref="Economy.MarketStock" />), which draws its stock anew.</summary>
public sealed record MarketRestock(CalendarDate Date) : TimelineEvent(Date);

/// <summary>
///     The outfit's scheduled jobs, in the order they complete; jobs completing on the same day keep the order they
///     were scheduled in. A unit has at most one job.
/// </summary>
public sealed class Timeline
{
    private readonly List<ScheduledJob> _jobs = [];

    /// <summary>Creates a timeline holding <paramref name="jobs" />.</summary>
    /// <exception cref="ArgumentException">Two jobs hold the same unit.</exception>
    public Timeline(IEnumerable<ScheduledJob> jobs)
    {
        foreach (var job in jobs)
            Schedule(job);
    }

    /// <summary>The jobs in work, in completion order.</summary>
    public IReadOnlyList<ScheduledJob> Jobs => _jobs;

    /// <summary>The job holding the unit <paramref name="unitId" />, or null if the unit isn't in work.</summary>
    public ScheduledJob? JobOf(int unitId) => _jobs.FirstOrDefault(job => job.UnitId == unitId);

    internal CalendarDate? NextCompletion => _jobs.Count == 0 ? null : _jobs[0].Completes;

    internal void Schedule(ScheduledJob job)
    {
        if (JobOf(job.UnitId) != null)
            throw new ArgumentException($"Unit #{job.UnitId} already has a job", nameof(job));

        var index = _jobs.FindLastIndex(scheduled => scheduled.Completes.Day <= job.Completes.Day) + 1;
        _jobs.Insert(index, job);
    }

    // Removes and returns the jobs that complete on or before date, in completion order.
    internal IReadOnlyList<ScheduledJob> CompleteDue(CalendarDate date)
    {
        var due = _jobs.TakeWhile(job => job.Completes.Day <= date.Day).ToList();
        _jobs.RemoveRange(0, due.Count);
        return due;
    }
}
