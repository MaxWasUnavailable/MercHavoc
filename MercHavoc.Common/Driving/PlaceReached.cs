using System;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Whether a vehicle stands at its place well enough: it stops within <see cref="Near" /> of it and stays until it is
///     further off than <see cref="Far" />. One that turns only while moving also stops anywhere within <see cref="Far" /> once
///     its place no longer lies ahead of it, since its turning circle can be wider than <see cref="Near" /> and it would drive
///     round the place without getting nearer.
/// </summary>
public static class PlaceReached
{
    /// <summary>How near its place a vehicle stops.</summary>
    public const float Near = 3f;

    /// <summary>How far a vehicle that stopped lets its place get before it drives again.</summary>
    public const float Far = 5f;

    // From this far round from the way it faces a place no longer lies ahead, in degrees.
    private const float Beside = 90f;

    /// <summary>
    ///     True when a vehicle <paramref name="off" /> its place, which lies <paramref name="way" /> degrees round from the way it
    ///     faces, stands well enough: whether it already <paramref name="stands" /> there, and whether it
    ///     <paramref name="pivots" />, that is turns without driving.
    /// </summary>
    public static bool Holds(float off, float way, bool stands, bool pivots) =>
        off < Near || off <= Far && (stands || !pivots && Math.Abs(way) >= Beside);
}
