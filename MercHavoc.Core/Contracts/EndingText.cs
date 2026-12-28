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
    public static string Outcome(ContractEnding ending) => ending switch
    {
        ContractEnding.Completed or ContractEnding.Withdrawn => Ending(ending),
        _ => $"failed, {Ending(ending)}"
    };

    /// <summary>
    ///     Why the contract failed ("time ran out") or the escape menu's Exit abandoned it (<paramref name="exitReason" />:
    ///     "enemies still arriving"); null for an ending without a reason.
    /// </summary>
    public static string? Reason(ContractEnding ending, ExitReason? exitReason) => ending switch
    {
        ContractEnding.Completed => null,
        ContractEnding.Withdrawn => exitReason is { } reason ? Reason(reason) : null,
        _ => Ending(ending)
    };

    private static string Reason(ExitReason reason) => reason switch
    {
        ExitReason.ObjectivesNotDone => "objectives not done",
        ExitReason.EnemiesStillArriving => "enemies still arriving",
        ExitReason.EnemiesRemain => "enemies remain",
        ExitReason.ExtractionRequired => "extraction required",
        _ => reason.ToString()
    };
}
