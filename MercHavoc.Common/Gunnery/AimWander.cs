using System;

namespace MercHavoc.Common.Gunnery;

/// <summary>The slow drift of an unsteady aim to either side of where it is meant: over it and past it every second or two.</summary>
public static class AimWander
{
    // Two swings that don't fall into step, in seconds, and the slower one's part of the drift.
    private const float Slow = 2.7f;
    private const float Quick = 1.6f;
    private const float SlowShare = 0.6f;

    // The part of a swing by which guns numbered one after the other are apart.
    private const float Apart = 0.618f;

    /// <summary>The offset at <paramref name="time" /> of the gun numbered <paramref name="gun" />, from -1 to 1.</summary>
    public static float At(int gun, float time) =>
        SlowShare * Swing(time / Slow + gun * Apart) + (1f - SlowShare) * Swing(time / Quick + gun * Apart * Apart);

    private static float Swing(float turns) => (float)Math.Sin(2d * Math.PI * turns);
}
