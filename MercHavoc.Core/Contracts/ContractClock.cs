namespace MercHavoc.Core.Contracts;

/// <summary>How pressing a contract's remaining time is.</summary>
public enum TimeUrgency
{
    /// <summary>At least <see cref="ContractClock.LowBelow" /> seconds left.</summary>
    Normal,

    /// <summary>Less than <see cref="ContractClock.LowBelow" /> seconds left.</summary>
    Low,

    /// <summary>Less than <see cref="ContractClock.CriticalBelow" /> seconds left.</summary>
    Critical
}

/// <summary>The remaining time of a contract's time limit as the mission HUD shows it.</summary>
/// <param name="Text">Minutes and seconds, rounded down ("14:52").</param>
/// <param name="Urgency">How pressing it is.</param>
public sealed record ClockReading(string Text, TimeUrgency Urgency);

/// <summary>Reads a contract's remaining time for the mission HUD.</summary>
public static class ContractClock
{
    /// <summary>Below this many seconds the time left is low.</summary>
    public const float LowBelow = 120f;

    /// <summary>Below this many seconds the time left is critical.</summary>
    public const float CriticalBelow = 30f;

    /// <summary>The reading of <paramref name="seconds" /> left.</summary>
    public static ClockReading Read(float seconds)
    {
        var whole = (int)seconds;
        var urgency = seconds < CriticalBelow ? TimeUrgency.Critical : seconds < LowBelow ? TimeUrgency.Low : TimeUrgency.Normal;
        return new ClockReading($"{whole / 60}:{whole % 60:00}", urgency);
    }
}
