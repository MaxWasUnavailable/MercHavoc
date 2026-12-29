using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     The way to a spot beside an opponent that keeps out of the player's <see cref="FireLane" />: straight where that passes
///     clear of it, else round behind the player or round beyond the opponent, whichever is shorter.
/// </summary>
public static class FlankWay
{
    /// <summary>
    ///     The point to drive at from <paramref name="at" /> on the way to <paramref name="spot" />, passing the
    ///     <paramref name="lane" />'s near end by <paramref name="room" /> and its far end by <paramref name="berth" />. From within
    ///     the lane that is the spot itself, which leads out of it.
    /// </summary>
    public static Vector2 Next(Vector2 at, Vector2 spot, FireLane lane, float room, float berth)
    {
        if (lane.Holds(at) || !lane.Crosses(at, spot))
            return spot;
        var ahead = Vector2.Normalize(lane.To - lane.From);
        var side = new Vector2(-ahead.Y, ahead.X);
        if (Vector2.Dot(spot - lane.From, side) < 0f)
            side = -side;
        var behind = Corners(lane.From - ahead * room, side * (lane.Width + room));
        var beyond = Corners(lane.To + ahead * berth, side * (lane.HalfWidth(Vector2.Distance(lane.From, lane.To) + berth) + room));
        var (first, second) = Length(behind) <= Length(beyond) ? behind : beyond;
        return lane.Crosses(at, second) ? first : second;

        float Length((Vector2 First, Vector2 Second) way) =>
            Vector2.Distance(at, way.First) + Vector2.Distance(way.First, way.Second) + Vector2.Distance(way.Second, spot);
    }

    private static (Vector2 First, Vector2 Second) Corners(Vector2 middle, Vector2 across) => (middle - across, middle + across);
}
