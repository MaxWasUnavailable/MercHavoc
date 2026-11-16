namespace MercHavoc.Core.Contracts;

/// <summary>The player-facing words for how a contract's mission ended.</summary>
public static class EndingText
{
    /// <summary>"completed", "time ran out", "objective failed", "unit lost" or "abandoned".</summary>
    public static string Ending(ContractEnding ending) => ending switch
    {
        ContractEnding.Completed => "completed",
        ContractEnding.TimeLimitExpired => "time ran out",
        ContractEnding.ObjectiveFailed => "objective failed",
        ContractEnding.UnitLost => "unit lost",
        ContractEnding.Withdrawn => "abandoned",
        _ => ending.ToString()
    };

    /// <summary>"completed", "abandoned", or "failed, " and the ending ("failed, time ran out").</summary>
    public static string Outcome(ContractEnding ending) =>
        ending is ContractEnding.Completed or ContractEnding.Withdrawn ? Ending(ending) : $"failed, {Ending(ending)}";
}
