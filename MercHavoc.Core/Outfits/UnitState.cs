using System;

namespace MercHavoc.Core.Outfits;

/// <summary>Whether a unit can deploy.</summary>
public enum UnitReadiness
{
    /// <summary>It can.</summary>
    Ready,

    /// <summary>It is in work on the timeline until its job completes.</summary>
    InWork,

    /// <summary>It is a wreck waiting for repair.</summary>
    Wreck
}

/// <summary>A unit's readiness (<see cref="Company.StateOf" />), with the job it is in work on.</summary>
public readonly record struct UnitState(UnitReadiness Readiness, ScheduledJob? Job)
{
    /// <summary>The days from <paramref name="today" /> until the job completes, or null when the unit isn't in work.</summary>
    public int? DaysLeft(CalendarDate today) => Readiness == UnitReadiness.InWork && Job != null ? Math.Max(0, Job.Completes.Day - today.Day) : null;
}
