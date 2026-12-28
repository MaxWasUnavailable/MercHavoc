using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Where a squad's rear block stands: vehicles that follow the leader behind the squad's members, such as units it
///     escorts. The block's first row is <see cref="Depth" /> behind the leader, its places in rows of <see cref="RowSize" />
///     <see cref="Spacing" /> apart, or one behind another while the squad files (<see cref="Place" />). While the squad
///     engages, behind is away from the threat (<see cref="Heading" />) and the first row lies beyond the engaging arc
///     (<see cref="BeyondArc" />). Where each vehicle goes is <see cref="RearBlock" />'s. A vehicle without its place in
///     reach follows the one ahead of it (<see cref="Behind" />).
/// </summary>
public static class SquadRear
{
    /// <summary>The places of a row of the block.</summary>
    public const int RowSize = 2;

    /// <summary>
    ///     How far behind the leader at <paramref name="leader" />, heading along <paramref name="heading" />, the block's first
    ///     row is: <paramref name="gap" /> behind the deepest of the places the members keep (<paramref name="kept" />), or
    ///     behind <paramref name="distance" />, the follow distance, where they are nearer; the follow distance without any.
    /// </summary>
    public static float Depth(Vector2 leader, Vector2 heading, IEnumerable<Vector2> kept, float distance, float gap)
    {
        var ahead = Ahead(heading);
        var depth = distance;
        foreach (var place in kept)
            depth = MathF.Max(depth, MathF.Max(Vector2.Dot(leader - place, ahead), distance) + gap);
        return depth;
    }

    /// <summary>
    ///     How far apart the block's places are, for a block at the follow distance <paramref name="distance" /> whose widest
    ///     vehicle reaches <paramref name="reach" />: two reaches and three give-way margins (<see cref="GiveWay.Margin" />),
    ///     and at least the follow distance, so that snapped to the grid and stopped short of their places neighbours stand
    ///     about as far apart as a file following one another does.
    /// </summary>
    public static float Spacing(float distance, float reach) => MathF.Max(distance, 2f * reach + 3f * GiveWay.Margin);

    /// <summary>
    ///     How far behind the leader the first row lies so as to stand <paramref name="gap" /> beyond the engaging arc of
    ///     <paramref name="radius" /> round a threat <paramref name="fromThreat" /> from the leader, behind being away from it.
    /// </summary>
    public static float BeyondArc(float fromThreat, float radius, float gap) => radius + gap - fromThreat;

    /// <summary>
    ///     The gap between the members' places and the block's first row, for members whose widest hull reaches
    ///     <paramref name="memberReach" /> and a block whose widest reaches <paramref name="rearReach" />: four fifths of the
    ///     block's <paramref name="spacing" />, and at least so far that a member standing at its place doesn't hold a place of the
    ///     first row (<see cref="GiveWay.Holds" />: their reaches and twice the give-way margin), so a vehicle of the block
    ///     coming round a member still drives on to its place.
    /// </summary>
    public static float Gap(float spacing, float memberReach, float rearReach) =>
        MathF.Max(spacing * 0.8f, memberReach + rearReach + 2f * GiveWay.Margin);

    /// <summary>
    ///     The place <paramref name="place" /> (from 0) of a block of <paramref name="count" /> behind the leader at
    ///     <paramref name="leader" /> heading along <paramref name="heading" /> (the map's x axis when zero): rows
    ///     <paramref name="spacing" /> apart from <paramref name="depth" /> behind it, the places of a row that far apart
    ///     across its track and a lone last place on it; or, when the squad <paramref name="files" />, one behind another
    ///     from that depth.
    /// </summary>
    public static Vector2 Place(Vector2 leader, Vector2 heading, int place, int count, float depth, float spacing, bool files)
    {
        var back = -Ahead(heading);
        if (files)
            return leader + back * (depth + spacing * place);
        var row = place / RowSize;
        var inRow = Math.Min(RowSize, count - row * RowSize);
        var across = (place % RowSize - (inRow - 1) * 0.5f) * spacing;
        return leader + back * (depth + spacing * row) + new Vector2(-back.Y, back.X) * across;
    }

    /// <summary>
    ///     The way behind lies against: <paramref name="heading" />, the leader's, or while the squad engages a
    ///     <paramref name="threat" />, the way from it to the leader at <paramref name="leader" />.
    /// </summary>
    public static Vector2 Heading(Vector2 heading, Vector2 leader, Vector2? threat) =>
        threat is { } at && at != leader ? leader - at : heading;

    /// <summary>
    ///     Where a vehicle at <paramref name="at" /> following one at <paramref name="ahead" /> at <paramref name="distance" />
    ///     goes: where it stands while within half that distance, or within it and in sight of the one ahead
    ///     (<paramref name="inSight" /> tells whether no obstacle stands between two points); else the point that far from the
    ///     one ahead on its side, or the one ahead itself when an obstacle stands between them.
    /// </summary>
    public static Vector2 Behind(Vector2 ahead, Vector2 at, float distance, Func<Vector2, Vector2, bool> inSight)
    {
        var away = at - ahead;
        var length = away.Length();
        if (length <= distance * 0.5f || length <= distance && inSight(at, ahead))
            return at;
        var point = ahead + away / length * distance;
        return inSight(ahead, point) ? point : ahead;
    }

    private static Vector2 Ahead(Vector2 heading) => heading == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(heading);
}
