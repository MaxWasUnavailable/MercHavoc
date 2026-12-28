using System;
using System.Numerics;

namespace MercHavoc.Common.Gunnery;

/// <summary>Where a shot that flies is aimed to meet a moving target.</summary>
public static class AimAhead
{
    // The flight to where the target will be is longer or shorter than to where it is; a few rounds settle it.
    private const int Rounds = 4;

    /// <summary>
    ///     The point to aim at from <paramref name="from" />: ahead of a target at <paramref name="target" /> by the part
    ///     <paramref name="lead" /> of the way it covers at <paramref name="velocity" /> while the shot flies, which takes
    ///     <paramref name="flight" /> seconds to a distance.
    /// </summary>
    public static Vector2 Of(Vector2 from, Vector2 target, Vector2 velocity, float lead, Func<float, float> flight)
    {
        var met = target;
        for (var i = 0; i < Rounds; i++)
            met = target + velocity * flight(Vector2.Distance(from, met));
        return target + (met - target) * lead;
    }
}
