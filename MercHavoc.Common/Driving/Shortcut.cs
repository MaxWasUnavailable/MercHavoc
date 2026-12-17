namespace MercHavoc.Common.Driving;

/// <summary>
///     How much room a vehicle keeps from obstacles when it takes a straight shortcut past the waypoints of its path. A
///     vehicle that turns in place needs its half width; one that turns only while moving (a wheeled vehicle) sweeps its
///     hull's reach round a corner, so it keeps that.
/// </summary>
public static class Shortcut
{
    /// <summary>The room kept beyond the hull.</summary>
    public const float Margin = 0.25f;

    /// <summary>
    ///     The radius of the circle that must pass clear of obstacles for a vehicle reaching <paramref name="reach" /> from
    ///     its centre and <paramref name="halfWidth" /> wide on either side to take a shortcut.
    /// </summary>
    public static float CastRadius(float reach, float halfWidth, bool turnsInPlace) => (turnsInPlace ? halfWidth : reach) + Margin;
}
