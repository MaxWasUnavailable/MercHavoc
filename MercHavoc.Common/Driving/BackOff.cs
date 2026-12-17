namespace MercHavoc.Common.Driving;

/// <summary>Which way a stuck tank or wheeled vehicle backs off, along the way it faces.</summary>
public static class BackOff
{
    /// <summary>A vehicle reverses toward what lies further round from the way it faces than this, in degrees.</summary>
    public const float ReverseAngle = 105f;

    /// <summary>Further round than this it reverses nearly straight, so going forward takes it back the way it came.</summary>
    public const float StraightAngle = 135f;

    /// <summary>
    ///     True to back off forward, false in reverse, for a vehicle that steered <paramref name="angle" /> degrees from the
    ///     way it faces at its <paramref name="strike" />th time stuck, from 1. One that drove forward reverses, one that
    ///     reversed nearly straight goes forward, and one that reversed at a slant tries both in turn.
    /// </summary>
    public static bool Forward(float angle, int strike) =>
        angle > StraightAngle || angle > ReverseAngle && strike % 2 == 0;
}
