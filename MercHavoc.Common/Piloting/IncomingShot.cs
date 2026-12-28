using System;
using System.Numerics;

namespace MercHavoc.Common.Piloting;

/// <summary>A shot in flight that can hit the vehicle: where it is and its velocity, in units per second.</summary>
public readonly record struct IncomingShot(Vector2 Position, Vector2 Velocity)
{
    /// <summary>
    ///     The seconds until the shot is beside <paramref name="point" />, with the way from its line to the point in
    ///     <paramref name="side" />; null for one that has passed the point, stands or keeps further than <paramref name="room" />
    ///     from it.
    /// </summary>
    public float? Reaches(Vector2 point, float room, out Vector2 side)
    {
        side = default;
        var speed = Velocity.Length();
        if (speed <= 0f)
            return null;
        var way = Velocity / speed;
        var from = point - Position;
        var ahead = Vector2.Dot(from, way);
        var left = new Vector2(-way.Y, way.X);
        var off = Vector2.Dot(from, left);
        if (ahead <= 0f || Math.Abs(off) >= room)
            return null;
        side = off < 0f ? -left : left;
        return ahead / speed;
    }
}
