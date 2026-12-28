using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Where the members of a squad keep station around their leader: in pairs, one of each pair on either side of the way
///     the squad faces, so that none stands ahead of the leader or in its way when it draws back. The first pair is
///     <see cref="Wide" /> to the sides and a little behind, each next pair <see cref="Row" /> further back, every other one
///     drawn in to <see cref="Narrow" />, so that neighbours stand about the follow distance apart. A slot depends only on its
///     number, so a member joining later moves no one else.
/// </summary>
public static class SquadFormation
{
    /// <summary>How far to the side the first pair stands, in follow distances.</summary>
    public const float Wide = 0.95f;

    /// <summary>How far to the side the second pair stands, in follow distances.</summary>
    public const float Narrow = 0.6f;

    /// <summary>How far behind the leader the first pair stands, in follow distances.</summary>
    public const float Back = 0.35f;

    /// <summary>How far each pair stands behind the one before it, in follow distances.</summary>
    public const float Row = 0.95f;

    /// <summary>
    ///     The slot <paramref name="slot" /> (from 0) around the leader at <paramref name="leader" /> for a squad facing along
    ///     <paramref name="heading" /> (any length; the map's x axis when zero), at a follow distance of
    ///     <paramref name="distance" />.
    /// </summary>
    public static Vector2 Slot(Vector2 leader, Vector2 heading, int slot, float distance)
    {
        var ahead = Ahead(heading);
        var right = new Vector2(ahead.Y, -ahead.X);
        var pair = slot / 2;
        var side = (pair % 2 == 0 ? Wide : Narrow) * (slot % 2 == 0 ? 1f : -1f);
        return leader + (right * side - ahead * (Back + Row * pair)) * distance;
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
}
