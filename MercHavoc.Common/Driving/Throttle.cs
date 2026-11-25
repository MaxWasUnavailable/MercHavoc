using System;

namespace MercHavoc.Common.Driving;

/// <summary>The drive input that makes a vehicle drive at a part of its speed.</summary>
public static class Throttle
{
    /// <summary>
    ///     The length of the drive input, up to 1, for <paramref name="speed" /> times the vehicle's full speed, by whether
    ///     its engine's force goes with the input or with the input <paramref name="squared" />.
    /// </summary>
    public static float Input(float speed, bool squared)
    {
        var part = Math.Clamp(speed, 0f, 1f);
        return squared ? (float)Math.Sqrt(part) : part;
    }
}
