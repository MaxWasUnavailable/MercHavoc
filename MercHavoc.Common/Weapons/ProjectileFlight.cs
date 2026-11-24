using System;

namespace MercHavoc.Common.Weapons;

/// <summary>How far a projectile flies.</summary>
public static class ProjectileFlight
{
    /// <summary>
    ///     The distance flown in <paramref name="seconds" /> by a projectile that starts at <paramref name="speed" /> and,
    ///     after <paramref name="coast" /> seconds, loses <paramref name="deceleration" /> of it per second until it stands
    ///     still; a negative deceleration speeds it up.
    /// </summary>
    public static float Distance(float speed, float deceleration, float seconds, float coast = 0f)
    {
        var steady = Math.Min(seconds, coast);
        var slowing = seconds - steady;
        if (deceleration > 0f)
            slowing = Math.Min(slowing, speed / deceleration);
        return speed * (steady + slowing) - deceleration * slowing * slowing / 2f;
    }
}
