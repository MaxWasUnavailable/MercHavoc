using System.Collections.Generic;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;

namespace MercHavoc.Plugin.Contracts;

/// <summary>A contract's mission as it ended, once its end screen showed: what the contract settles with when the mission is left.</summary>
internal sealed class ConcludedRun(
    Contract contract,
    MissionReport report,
    MissionOutcome outcome,
    IReadOnlyDictionary<string, MissionObjective.ObjectiveState> objectives,
    ExitReason? exitReason)
{
    /// <summary>The contract.</summary>
    public Contract Contract { get; } = contract;

    /// <summary>How the mission ended and the bonus objectives completed.</summary>
    public MissionReport Report { get; } = report;

    /// <summary>What happened to the outfit's units and the enemy.</summary>
    public MissionOutcome Outcome { get; } = outcome;

    /// <summary>The state of each of the contract's objectives found in the mission, by objective id.</summary>
    public IReadOnlyDictionary<string, MissionObjective.ObjectiveState> Objectives { get; } = objectives;

    /// <summary>Why the escape menu's Exit abandoned the contract, or null when it didn't.</summary>
    public ExitReason? ExitReason { get; } = exitReason;
}
