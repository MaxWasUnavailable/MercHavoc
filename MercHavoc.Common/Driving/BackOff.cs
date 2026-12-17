using System;

namespace MercHavoc.Common.Driving;

/// <summary>Which way a stuck tank or wheeled vehicle backs off, along the way it faces or, for a wheeled one, turning.</summary>
public static class BackOff
{
    /// <summary>How far round from the way it faces a wheeled vehicle steers to swing its hull while backing off, in degrees.</summary>
    public const float SwingAngle = 60f;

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

    /// <summary>
    ///     The angle from the way it faces, in degrees counter-clockwise, at which a wheeled vehicle backs off at its
    ///     <paramref name="strike" />th time stuck while steering <paramref name="way" /> degrees round. With only its tail at
    ///     an obstacle it drives forward turning toward the way; with only its nose at one it reverses with its tail swung away
    ///     from the way, so the nose comes round to it; otherwise it backs off along the way it faces (<see cref="Forward" />).
    /// </summary>
    public static float Wheeled(float way, int strike, bool noseBlocked, bool tailBlocked)
    {
        var side = way < 0f ? -1f : 1f;
        if (tailBlocked && !noseBlocked)
            return side * SwingAngle;
        if (noseBlocked && !tailBlocked)
            return -side * (180f - SwingAngle);
        return Forward(Math.Abs(way), strike) ? 0f : 180f;
    }
}
