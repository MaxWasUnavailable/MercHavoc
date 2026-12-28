using System;

namespace MercHavoc.Common.Weapons;

/// <summary>How far a projectile flies.</summary>
public static class ProjectileFlight
{
    private const int Halvings = 16;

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

    /// <summary>
    ///     How long such a projectile takes to fly <paramref name="distance" />, in seconds; all its <paramref name="life" />
    ///     for a distance it doesn't reach.
    /// </summary>
    public static float Seconds(float speed, float deceleration, float life, float distance, float coast = 0f)
    {
        float from = 0f, to = life;
        for (var i = 0; i < Halvings; i++)
        {
            var middle = (from + to) / 2f;
            if (Distance(speed, deceleration, middle, coast) < distance)
                from = middle;
            else
                to = middle;
        }

        return to;
    }
}
