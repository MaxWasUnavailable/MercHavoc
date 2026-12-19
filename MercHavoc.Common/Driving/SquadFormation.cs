using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Where the members of a squad keep station around their leader: one slot each on an arc behind the leader's
///     heading, at the follow distance. The first slot is straight behind the leader, each next pair 60° further round on
///     either side (one follow distance from its neighbours), five to a ring, and a further ring at twice the distance.
///     A slot depends only on its number, so a member joining later moves no one else.
/// </summary>
public static class SquadFormation
{
    /// <summary>The slots on one ring.</summary>
    public const int RingSize = 5;

    // The angle between neighbouring slots of a ring, as seen from the leader: a chord of one ring radius.
    private const float SlotAngle = MathF.PI / 3f;

    // Each slot of a ring in steps of SlotAngle from straight behind: behind, then alternately one side and the other.
    private static readonly int[] Steps = [0, -1, 1, -2, 2];

    /// <summary>
    ///     The slot <paramref name="slot" /> (from 0) around the leader at <paramref name="leader" /> heading along
    ///     <paramref name="heading" /> (any length; the map's x axis when zero), <paramref name="distance" /> from it on the
    ///     first ring.
    /// </summary>
    public static Vector2 Slot(Vector2 leader, Vector2 heading, int slot, float distance)
    {
        var ring = slot / RingSize;
        return leader + Rotate(-Ahead(heading), Steps[slot % RingSize] * SlotAngle) * distance * (ring + 1);
    }

    /// <summary>
    ///     The place <paramref name="place" /> (from 0) of a squad filing behind the leader, for when walls leave no room
    ///     beside it: the first at the follow distance straight behind it, each next <see cref="FileSpacing" /> further,
    ///     for a squad whose widest member reaches <paramref name="reach" /> from its centre.
    /// </summary>
    public static Vector2 Column(Vector2 leader, Vector2 heading, int place, float distance, float reach) =>
        leader - Ahead(heading) * (distance + FileSpacing(distance, reach) * place);

    /// <summary>
    ///     How far apart the places of a file are: two of the widest member's reaches and the give-way margin
    ///     (<see cref="GiveWay.Margin" />), so neighbours keep clear of each other's hulls, and at least half the follow
    ///     distance.
    /// </summary>
    public static float FileSpacing(float distance, float reach) => MathF.Max(distance * 0.5f, 2f * reach + GiveWay.Margin);

    private static Vector2 Ahead(Vector2 heading) => heading == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(heading);

    private static Vector2 Rotate(Vector2 v, float angle)
    {
        var (sin, cos) = (MathF.Sin(angle), MathF.Cos(angle));
        return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }
}
