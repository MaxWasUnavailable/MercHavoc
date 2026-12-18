using System;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     The shortest way between two points that keeps out of a round room, such as the room kept from a vehicle's hull:
///     straight where that passes clear of it, otherwise along the tangents and round the room's edge.
/// </summary>
public static class RoundWay
{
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
    ///     Where to head from <paramref name="from" /> for <paramref name="to" /> outside the room of
    ///     <paramref name="radius" /> round <paramref name="centre" />: <paramref name="to" /> where the straight way passes
    ///     clear of the room or either end is within it, otherwise the point of the room's edge where the way round it on the
    ///     shorter side leaves the straight line.
    /// </summary>
    public static Vector2 Via(Vector2 from, Vector2 to, Vector2 centre, float radius)
    {
        var (a, b) = (from - centre, to - centre);
        var da = a.Length();
        if (da <= radius || b.Length() <= radius || Passing(centre, from, to) >= radius)
            return to;

        var turn = MathF.Acos(radius / da) * (a.X * b.Y - a.Y * b.X >= 0f ? 1f : -1f);
        var (sin, cos) = (MathF.Sin(turn), MathF.Cos(turn));
        var edge = a / da * radius;
        return centre + new Vector2(edge.X * cos - edge.Y * sin, edge.X * sin + edge.Y * cos);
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
