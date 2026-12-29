namespace MercHavoc.Common.Tactics;

/// <summary>Whether a vehicle that finishes its target keeps to it while another opponent is nearer.</summary>
public static class TargetKept
{
    /// <summary>How near another opponent is a danger that is dealt with first.</summary>
    public const float Danger = 20f;

    // The part of the target's distance within which the other one is.
    private const float Nearer = 0.5f;

    // How many times as far as the nearest opponent another one is about as near.
    private const float AsNear = 1.25f;

    /// <summary>
    ///     True to keep to a target <paramref name="target" /> away with the nearest opponent <paramref name="nearest" /> away: unless
    ///     that one has walked up to the vehicle and is less than half as far.
    /// </summary>
    public static bool Keeps(float target, float nearest) => nearest > Danger || nearest >= target * Nearer;

    /// <summary>
    ///     True for an opponent <paramref name="distance" /> away that is about as near as the nearest one, <paramref name="nearest" />
    ///     away: of those a vehicle takes the most worn for its next target.
    /// </summary>
    public static bool IsAsNear(float distance, float nearest) => distance <= nearest * AsNear;
}
