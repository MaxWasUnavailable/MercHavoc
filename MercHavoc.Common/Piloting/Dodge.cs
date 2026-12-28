using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Piloting;

/// <summary>A shot in flight that can hit the vehicle: where it is and its velocity, in units per second.</summary>
public readonly record struct IncomingShot(Vector2 Position, Vector2 Velocity);

/// <summary>How a vehicle that stands in a fight gets out of the way of shots slow enough for it.</summary>
public static class Dodge
{
    /// <summary>The speed of the fastest shot a vehicle dodges, in units per second.</summary>
    public const float Fastest = 100f;

    /// <summary>How long before a shot is there a vehicle starts to dodge it, in seconds.</summary>
    public const float Notice = 1.2f;

    // The room between hull and shot below which the vehicle dodges, how far a dodge leads, and the least worth it.
    private const float Room = 1f;
    private const float Length = 3f;
    private const float Least = 1f;

    /// <summary>
    ///     Where a vehicle at <paramref name="position" />, whose hull reaches <paramref name="hull" /> from its centre, goes to
    ///     dodge the first of <paramref name="shots" /> to hit it: across the shot's way to the side of it the vehicle is on, or
    ///     to the other, within <see cref="Sidestep.Reach" /> of its <paramref name="place" /> and where it is
    ///     <paramref name="open" /> to stand. Null with no such shot and with nowhere to go.
    /// </summary>
    public static Vector2? From(IEnumerable<IncomingShot> shots, Vector2 position, Vector2 place, float hull, Func<Vector2, bool> open)
    {
        var soonest = Notice;
        Vector2? across = null;
        foreach (var shot in shots)
        {
            var speed = shot.Velocity.Length();
            if (speed is <= 0f or > Fastest)
                continue;
            var way = shot.Velocity / speed;
            var from = position - shot.Position;
            var ahead = Vector2.Dot(from, way);
            var left = new Vector2(-way.Y, way.X);
            var off = Vector2.Dot(from, left);
            if (ahead <= 0f || ahead / speed >= soonest || Math.Abs(off) >= hull + Room)
                continue;
            soonest = ahead / speed;
            across = off < 0f ? -left : left;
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
