using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Where the members of a squad keep station around their leader: one slot each, at the follow distance on an arc
///     behind the leader's heading, a further ring at twice the distance for every <see cref="RingSize" /> members.
///     Neighbouring slots are at least the follow distance apart.
/// </summary>
public static class SquadFormation
{
    /// <summary>The slots on one ring.</summary>
    public const int RingSize = 5;

    // The angle between neighbouring slots of a ring, as seen from the leader: a chord of one ring radius.
    private const float SlotAngle = MathF.PI / 3f;

    /// <summary>
    ///     The slot <paramref name="slot" /> (from 0) of a squad of <paramref name="slots" /> around the leader at
    ///     <paramref name="leader" /> heading along <paramref name="heading" /> (any length; the map's x axis when zero),
    ///     <paramref name="distance" /> from it on the first ring.
    /// </summary>
    public static Vector2 Slot(Vector2 leader, Vector2 heading, int slot, int slots, float distance)
    {
        var ring = slot / RingSize;
        var onRing = Math.Min(RingSize, slots - ring * RingSize);
        var angle = (slot % RingSize - (onRing - 1) / 2f) * SlotAngle;
        return leader + Rotate(-Ahead(heading), angle) * distance * (ring + 1);
    }

    /// <summary>
    ///     The places to keep station at for the slot, best first: the slot itself, the slot at half the distance, and a spot
    ///     of the slot's own in a column behind the leader, for when walls leave no room beside it.
    /// </summary>
    public static IEnumerable<Vector2> Spots(Vector2 leader, Vector2 heading, int slot, int slots, float distance)
    {
        var spot = Slot(leader, heading, slot, slots, distance);
        yield return spot;
        yield return leader + (spot - leader) / 2f;
        yield return leader - Ahead(heading) * distance * (1.5f + 0.5f * slot);
    }

    private static Vector2 Ahead(Vector2 heading) => heading == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(heading);

    private static Vector2 Rotate(Vector2 v, float angle)
    {
        var (sin, cos) = (MathF.Sin(angle), MathF.Cos(angle));
        return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }
}
