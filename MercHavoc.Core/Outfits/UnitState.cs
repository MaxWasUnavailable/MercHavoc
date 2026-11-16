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
public readonly record struct UnitState(UnitReadiness Readiness, ScheduledJob? Job);
