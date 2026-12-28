using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Whether a squad member stays where it is instead of finishing its way to its place, while the leader stands still and
///     the member is out of the leader's line of fire. It starts to stay when it has to give way at most one follow distance from
///     its place and at least <see cref="Clear" /> from the leader; near an opponent it does so anywhere at most one follow
///     distance from its place or <see cref="Far" /> from the leader, and giving way keeps it off the leader's hull. It goes on
///     staying until the leader moves, the leader's line of fire comes to it or it is further off than that: without an
///     opponent, more than one follow distance from its place.
/// </summary>
public sealed class SquadStay
{
    /// <summary>The nearest to the leader that a member giving way stays, in follow distances.</summary>
    public const float Clear = 0.75f;

    /// <summary>The furthest from the leader that a member stays away from its place near an opponent, in follow distances.</summary>
    public const float Far = 1.5f;

    /// <summary>How far beyond the edge of the leader's line of fire a member in it heads, so it is still quick at the edge.</summary>
    public const float Beyond = 4f;

    /// <summary>True while the member stays where it is.</summary>
    public bool Stays { get; private set; }

    /// <summary>
    ///     Decides for a member <paramref name="fromLeader" /> from its leader and <paramref name="fromPlace" /> from its place,
    ///     with the leader <paramref name="still" />, the member <paramref name="inLine" /> of its fire or
    ///     <paramref name="hampered" /> by having to give way, and an opponent near (<paramref name="threatened" />).
    /// </summary>
    public bool Step(bool still, bool inLine, bool hampered, bool threatened, float fromLeader, float fromPlace, float followDistance)
    {
        var atPlace = fromPlace <= followDistance;
        var starts = threatened || hampered && atPlace && fromLeader >= Clear * followDistance;
        return Stays = still && !inLine && (atPlace || threatened && fromLeader <= Far * followDistance) && (Stays || starts);
    }

    /// <summary>
    ///     Where a member at <paramref name="position" /> in the leader's line of fire drives to: out of the
    ///     <paramref name="lane" /> on the nearer side, <see cref="Beyond" /> past its edge. Within the
    ///     <paramref name="followDistance" /> of the leader it draws away from it by as much as it goes aside, so a vehicle that
    ///     faces the leader reverses out rather than turn into it; not where that would take it past the lane's end.
    /// </summary>
    public static Vector2 Aside(Vector2 position, FireLane lane, float followDistance)
    {
        var straight = lane.Clear(position, Beyond);
        if (Vector2.Distance(position, lane.From) >= followDistance)
            return straight;
        var back = position + Vector2.Normalize(lane.To - lane.From) * Vector2.Distance(position, straight);
        return lane.Holds(back) ? lane.Clear(back, Beyond) : straight;
    }

    /// <summary>Sends the member on its way again.</summary>
    public void Reset() => Stays = false;
}
