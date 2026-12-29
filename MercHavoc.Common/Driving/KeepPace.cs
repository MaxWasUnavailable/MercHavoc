using System;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     How a vehicle keeps a place that moves with its leader: it drives to where the place will be in <see cref="Horizon" />
///     seconds, at the speed that takes it there by then. At its place it so drives as fast as the leader; behind it, faster by
///     what it lags; ahead of it, slower, and it waits rather than turn back while the leader is on its way to it. To a place
///     that stands, such as one in a <see cref="SquadPost" />, it slows down as it nears it, so it stops there without running past.
/// </summary>
public static class KeepPace
{
    /// <summary>The time in which a vehicle makes up for the distance to its place, in seconds.</summary>
    public const float Horizon = 1.5f;

    /// <summary>How far to the side of its place's way a vehicle ahead of its place waits for it, rather than drive across.</summary>
    public const float Beside = 3f;

    /// <summary>
    ///     The point to drive to from <paramref name="position" /> for a place at <paramref name="place" /> that moves at
    ///     <paramref name="velocity" />: where it will be, less what of the way there leads back against its motion;
    ///     <paramref name="position" /> itself to wait.
    /// </summary>
    public static Vector2 Ahead(Vector2 position, Vector2 place, Vector2 velocity)
    {
        var speed = velocity.Length();
        if (speed < GiveWay.Moving)
            return place;
        var to = place + velocity * Horizon;
        var way = velocity / speed;
        var along = Vector2.Dot(to - position, way);
        if (along >= 0f)
            return to;
        var beside = to - way * along;
        return Vector2.Distance(beside, position) < Beside ? position : beside;
    }

    /// <summary>The speed for a point <paramref name="distance" /> away, in units per second.</summary>
    public static float Speed(float distance) => distance / Horizon;
}
