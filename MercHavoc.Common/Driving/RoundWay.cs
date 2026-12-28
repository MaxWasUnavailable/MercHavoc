using System;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     The shortest way between two points that keeps out of a round room, such as the room kept from a vehicle's hull:
///     straight where that passes clear of it, otherwise along the tangents and round the room's edge.
/// </summary>
public static class RoundWay
{
    // How far round the room from a vehicle the point it steers for lies at least, in radians.
    private const float Step = MathF.PI / 6f;

    /// <summary>
    ///     The length of the shortest way from <paramref name="from" /> to <paramref name="to" /> outside the room of
    ///     <paramref name="radius" /> round <paramref name="centre" />; the straight way when either end is within the room.
    /// </summary>
    public static float Length(Vector2 from, Vector2 to, Vector2 centre, float radius)
    {
        var straight = Vector2.Distance(from, to);
        var (a, b) = (from - centre, to - centre);
        var (da, db) = (a.Length(), b.Length());
        if (da <= radius || db <= radius || Passing(centre, from, to) >= radius)
            return straight;

        var between = MathF.Acos(Math.Clamp(Vector2.Dot(a, b) / (da * db), -1f, 1f));
        var arc = between - MathF.Acos(radius / da) - MathF.Acos(radius / db);
        return MathF.Sqrt(da * da - radius * radius) + MathF.Sqrt(db * db - radius * radius) + radius * MathF.Max(arc, 0f);
    }

    /// <summary>
    ///     The point to steer for from <paramref name="from" /> on that way: <paramref name="to" /> itself where the straight way
    ///     keeps clear, otherwise a point on the tangent to the room, on the shorter way round.
    /// </summary>
    public static Vector2 Toward(Vector2 from, Vector2 to, Vector2 centre, float radius)
    {
        var (a, b) = (from - centre, to - centre);
        var (da, db) = (a.Length(), b.Length());
        if (da == 0f || db <= radius || Passing(centre, from, to) >= radius)
            return to;
        var between = MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b));
        var tangent = da <= radius ? 0f : MathF.Acos(radius / da);
        var round = MathF.Max(tangent, Step);
        if (round >= MathF.Abs(between))
            return to;
        return centre + Vector2.Transform(a / da * radius / MathF.Cos(round - tangent), Matrix3x2.CreateRotation(MathF.Sign(between) * round));
    }

    /// <summary>How close the straight way from <paramref name="from" /> to <paramref name="to" /> passes <paramref name="point" />.</summary>
    public static float Passing(Vector2 point, Vector2 from, Vector2 to)
    {
        var way = to - from;
        var length = way.LengthSquared();
        var along = length == 0f ? 0f : Math.Clamp(Vector2.Dot(point - from, way) / length, 0f, 1f);
        return Vector2.Distance(point, from + way * along);
    }
}
