using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Piloting;

/// <summary>How a vehicle that stands in a fight gets out of the way of shots slow enough for it.</summary>
public static class Dodge
{
    /// <summary>The speed of the fastest shot a vehicle dodges, in units per second.</summary>
    public const float Fastest = 100f;

    // How far a dodge leads, and the least worth it.
    private const float Length = 3f;
    private const float Least = 1f;

    /// <summary>
    ///     Where a vehicle at <paramref name="position" />, whose hull reaches <paramref name="hull" /> from its centre, goes to
    ///     dodge the first of <paramref name="shots" /> to come at it (<see cref="UnderFire" />): across the shot's way to the side
    ///     of it the vehicle is on, or to the other, within <see cref="Sidestep.Reach" /> of its <paramref name="place" /> and where
    ///     it is <paramref name="open" /> to stand. Null with no such shot and with nowhere to go.
    /// </summary>
    public static Vector2? From(IEnumerable<IncomingShot> shots, Vector2 position, Vector2 place, float hull, Func<Vector2, bool> open)
    {
        var soonest = UnderFire.Notice;
        Vector2? across = null;
        foreach (var shot in shots)
        {
            if (shot.Velocity.Length() > Fastest || shot.Reaches(position, hull + UnderFire.Room, out var beside) is not { } seconds || seconds >= soonest)
                continue;
            soonest = seconds;
            across = beside;
        }

        return across is not { } side ? null : To(side) ?? To(-side);

        Vector2? To(Vector2 way)
        {
            var to = position + way * Length;
            var off = to - place;
            if (off.Length() > Sidestep.Reach)
                to = place + Vector2.Normalize(off) * Sidestep.Reach;
            return Vector2.Dot(to - position, way) >= Least && open(to) ? to : null;
        }
    }
}
