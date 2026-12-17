using System;

namespace MercHavoc.Common.Driving;

/// <summary>
///     How much room a vehicle keeps from obstacles when it takes a straight shortcut past the waypoints of its path. A
///     vehicle that turns in place needs its half width; one that turns only while moving (a wheeled vehicle) sweeps its
///     hull's reach round a corner, so it keeps that, or as much of it as it has where it is, so that a vehicle already
///     close to a wall can still drive along it.
/// </summary>
public static class Shortcut
{
    /// <summary>The room kept beyond the hull.</summary>
    public const float Margin = 0.25f;

    // Below the room the vehicle has, so the circle doesn't start on the obstacle nearest to it.
    private const float Gap = 0.05f;

    /// <summary>
    ///     The radius of the circle that must pass clear of obstacles for a vehicle reaching <paramref name="reach" /> from
    ///     its centre and <paramref name="halfWidth" /> wide on either side to take a shortcut, with <paramref name="room" />
    ///     from its centre to the nearest obstacle.
    /// </summary>
    public static float CastRadius(float reach, float halfWidth, bool turnsInPlace, float room)
    {
        var least = halfWidth + Margin;
        return turnsInPlace ? least : Math.Max(least, Math.Min(reach + Margin, room - Gap));
    }
}
