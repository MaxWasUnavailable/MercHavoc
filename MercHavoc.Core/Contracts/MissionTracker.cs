using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>What happened in a contract's mission.</summary>
/// <param name="Ending">How it ended.</param>
/// <param name="BonusObjectivesCompleted">The contract's bonus objectives (<see cref="Contract.Bonuses" />) that were completed.</param>
public sealed record MissionReport(ContractEnding Ending, int BonusObjectivesCompleted)
{
    /// <summary>The pieces collected or destroyed beyond the share of the contract's <see cref="Contract.Rest" /> objective.</summary>
    public int RestPieces { get; init; }
}

/// <summary>Why the escape menu's Exit abandoned a contract.</summary>
public enum ExitReason
{
    /// <summary>An objective of the contract, required or bonus, was not completed; hidden ones and the pieces beyond a share don't count.</summary>
    ObjectivesNotDone,

    /// <summary>Every objective was completed, but the contract has no force of its own, so only the extraction completes it.</summary>
    ExtractionRequired,

    /// <summary>Every objective was completed, but the mission's enemies were not finite (<see cref="EnemyForce.Finite" />).</summary>
    EnemiesStillArriving,

    /// <summary>Every objective was completed and the enemies were finite, but some were alive.</summary>
    EnemiesRemain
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
    ///     its objectives but for hidden ones (<see cref="ContractObjective.Hidden" />) and the pieces beyond a share (<see cref="Contract.Rest" />) is settled in <paramref name="objectives" /> (<see cref="ObjectiveOutcomes.Settled" />) and the area is safe
    ///     (<see cref="EnemyForce.AreaSafe" />); otherwise it is abandoned. A failure recorded before stays. An abandonment
    ///     keeps its <see cref="ExitReason" />: objectives left, then no force of its own, then enemies arriving, then
    ///     enemies alive.
    /// </summary>
    public void RecordExit(Contract contract, ObjectiveOutcomes objectives, MissionEnemies enemies)
    {
        if (Ending is not (null or ContractEnding.Completed))
            return;
        ExitReason = Abandons(contract, objectives, () => enemies);
        Ending = ExitReason == null ? ContractEnding.Completed : ContractEnding.Withdrawn;
    }

    /// <summary>
    ///     True when leaving through the escape menu's Exit now would complete the contract (<see cref="RecordExit" />);
    ///     records nothing. <paramref name="enemies" /> is read only once the ending and the objectives allow it.
    /// </summary>
    public bool ExitCompletes(Contract contract, ObjectiveOutcomes objectives, Func<MissionEnemies> enemies) =>
        Ending is (null or ContractEnding.Completed) && Abandons(contract, objectives, enemies) == null;

    // Why the escape menu's Exit would abandon the contract, in the order RecordExit keeps; null when it would complete it.
    private static ExitReason? Abandons(Contract contract, ObjectiveOutcomes objectives, Func<MissionEnemies> read)
    {
        if (!contract.Objectives.Where(o => !o.Hidden && o.Spec?.Rest == null).All(objectives.Settled))
            return Contracts.ExitReason.ObjectivesNotDone;
        if (contract.Force == null)
            return Contracts.ExitReason.ExtractionRequired;
        var enemies = read();
        return !EnemyForce.Finite(contract, enemies) ? Contracts.ExitReason.EnemiesStillArriving
            : !EnemyForce.AreaSafe(contract, enemies) ? Contracts.ExitReason.EnemiesRemain
            : null;
    }

    /// <summary>The mission's report once it is over.</summary>
    public MissionReport Report(int bonusObjectivesCompleted, int restPieces = 0) =>
        new(Ending ?? ContractEnding.Withdrawn, bonusObjectivesCompleted) { RestPieces = restPieces };
}
