namespace MercHavoc.Common.Tactics;

/// <summary>Whether a vehicle that finishes its target keeps to it while another opponent is nearer.</summary>
public static class TargetKept
{
    /// <summary>How near another opponent is a danger that is dealt with first.</summary>
    public const float Danger = 20f;

    // The part of the target's distance within which the other one is.
    private const float Nearer = 0.5f;

    /// <summary>
    ///     True to keep to a target <paramref name="target" /> away with the nearest opponent <paramref name="nearest" /> away: unless
    ///     that one has walked up to the vehicle and is less than half as far.
    /// </summary>
    public static bool Keeps(float target, float nearest) => nearest > Danger || nearest >= target * Nearer;
}
