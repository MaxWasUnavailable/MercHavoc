using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Where a squad member keeps station so as to stand spread from the others: its place, unless another (a member, the
///     player) is within the spacing of it. Then it takes the open point near it that is furthest from them, up to the
///     spacing, less a quarter of how far it moves, from rings of <see cref="Directions" /> points at half the spacing and at
///     the spacing round the place, none further from the leader than the place and a quarter of the spacing. With no
///     open point further from the others it keeps the place, so where the way is narrow the squad closes up.
/// </summary>
public static class SquadSpread
{
    /// <summary>The points of each ring round the place.</summary>
    public const int Directions = 8;

    private const float Shift = 0.25f;

    /// <summary>
    ///     The point near <paramref name="place" /> of a member following the leader at <paramref name="leader" /> to stand
    ///     <paramref name="spacing" /> from the <paramref name="others" />, of those <paramref name="open" /> takes.
    /// </summary>
    public static Vector2 Place(Vector2 place, Vector2 leader, IReadOnlyList<Vector2> others, float spacing, Func<Vector2, bool> open)
    {
        float Clear(Vector2 point) => others.Count == 0 ? spacing : MathF.Min(others.Min(other => Vector2.Distance(other, point)), spacing);

        var kept = Clear(place);
        if (kept >= spacing)
            return place;

        var furthest = Vector2.Distance(place, leader) + spacing / 4f;
        var points = from ring in new[] { 0.5f, 1f }
            from i in Enumerable.Range(0, Directions)
            let angle = i * MathF.PI * 2f / Directions
            let point = place + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * spacing * ring
            where Vector2.Distance(point, leader) <= furthest
            let score = Clear(point) - Shift * spacing * ring
            where score > kept
            orderby score descending
            select point;
        foreach (var point in points)
            if (open(point))
                return point;
        return place;
    }
}
