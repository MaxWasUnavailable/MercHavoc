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

    /// <summary>
    ///     "completed", "abandoned", or "failed, " and the ending ("failed, time ran out"); an abandonment by the escape
    ///     menu's Exit says why (<paramref name="exitReason" />: "abandoned: enemies are still arriving").
    /// </summary>
    public static string Outcome(ContractEnding ending, ExitReason? exitReason = null) => ending switch
    {
        ContractEnding.Withdrawn when exitReason is { } reason => $"{Ending(ending)}: {Reason(reason)}",
        ContractEnding.Completed or ContractEnding.Withdrawn => Ending(ending),
        _ => $"failed, {Ending(ending)}"
    };

    private static string Reason(ExitReason reason) => reason switch
    {
        ExitReason.ObjectivesNotDone => "objectives not done",
        ExitReason.EnemiesStillArriving => "enemies are still arriving",
        ExitReason.EnemiesRemain => "enemies remain",
        ExitReason.ExtractionRequired => "this contract ends at the extraction",
        _ => reason.ToString()
    };
}
