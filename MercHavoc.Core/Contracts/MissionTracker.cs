namespace MercHavoc.Core.Contracts;

/// <summary>What happened in a contract's mission.</summary>
/// <param name="Ending">How it ended.</param>
/// <param name="BonusObjectivesCompleted">The contract's bonus objectives that were completed.</param>
public sealed record MissionReport(ContractEnding Ending, int BonusObjectivesCompleted);

/// <summary>Records how a contract's mission ends while it runs: the first ending counts, and none means the contract is abandoned.</summary>
public sealed class MissionTracker
{
    /// <summary>The first ending recorded, or null.</summary>
    public ContractEnding? Ending { get; private set; }

    /// <summary>Records <paramref name="ending" /> unless the mission has already ended.</summary>
    public void Record(ContractEnding ending) => Ending ??= ending;

    /// <summary>The mission's report once it is over.</summary>
    public MissionReport Report(int bonusObjectivesCompleted) => new(Ending ?? ContractEnding.Withdrawn, bonusObjectivesCompleted);
}
