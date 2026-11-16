using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>What happened in a contract's mission.</summary>
/// <param name="Ending">How it ended.</param>
/// <param name="BonusObjectivesCompleted">The contract's bonus objectives that were completed.</param>
public sealed record MissionReport(ContractEnding Ending, int BonusObjectivesCompleted);

/// <summary>Why the escape menu's Exit abandoned a contract.</summary>
public enum ExitReason
{
    /// <summary>An objective of the contract, required or bonus, was not completed.</summary>
    ObjectivesNotDone,

    /// <summary>Every objective was completed, but the mission's enemies were not finite.</summary>
    EnemiesStillArriving
}

/// <summary>
///     Records how a contract's mission ends while it runs: the first ending counts, and none means the contract is
///     abandoned. Leaving through the escape menu's Exit is decided by <see cref="RecordExit" />.
/// </summary>
public sealed class MissionTracker
{
    /// <summary>The ending recorded, or null.</summary>
    public ContractEnding? Ending { get; private set; }

    /// <summary>Why the escape menu's Exit abandoned the contract, or null when it didn't.</summary>
    public ExitReason? ExitReason { get; private set; }

    /// <summary>Records <paramref name="ending" /> unless the mission has already ended.</summary>
    public void Record(ContractEnding ending) => Ending ??= ending;

    /// <summary>
    ///     Records leaving the mission through the escape menu's Exit: the contract is completed only when every one of
    ///     its objectives, bonus ones included, is in <paramref name="completedObjectives" /> (by id) and the mission's
    ///     enemies are finite (<see cref="EnemyForce.Finite" />), so the area is safe; otherwise it is abandoned. A failure
    ///     recorded before stays. An abandonment keeps its <see cref="ExitReason" />: objectives left before enemies.
    /// </summary>
    public void RecordExit(Contract contract, IReadOnlyCollection<string> completedObjectives, MissionSpawns spawns)
    {
        if (Ending is not (null or ContractEnding.Completed))
            return;
        ExitReason = !contract.Objectives.All(o => completedObjectives.Contains(o.Id)) ? Contracts.ExitReason.ObjectivesNotDone
            : !EnemyForce.Finite(contract, spawns) ? Contracts.ExitReason.EnemiesStillArriving
            : null;
        Ending = ExitReason == null ? ContractEnding.Completed : ContractEnding.Withdrawn;
    }

    /// <summary>The mission's report once it is over.</summary>
    public MissionReport Report(int bonusObjectivesCompleted) => new(Ending ?? ContractEnding.Withdrawn, bonusObjectivesCompleted);
}
