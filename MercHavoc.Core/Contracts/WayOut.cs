using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     Where a squad enters that meets the player's unit on its way to a delivery point (<see cref="ForcePlacementKind.Ahead" />):
///     on open ground on the straight line between the two, out of the player's sight
///     (<see cref="SpawnSites.MinPlayerDistance" />), or as far beyond a delivery point nearer than that.
/// </summary>
public static class WayOut
{
    /// <summary>The least distance between an entry and the force's units already standing.</summary>
    public const float Spacing = 30f;

    /// <summary>The most spots looked at for an entry.</summary>
    public const int Tries = 100;

    /// <summary>The point <paramref name="distance" /> from the player's unit in the direction of the delivery point, which it may lie beyond.</summary>
    public static Vector2 Ahead(Vector2 player, Vector2 delivery, float distance) =>
        player == delivery ? player : player + Vector2.Normalize(delivery - player) * distance;

    /// <summary>
    ///     The entry: the first <paramref name="clear" /> one of the <paramref name="ground" />'s points nearest the point
    ///     <see cref="SpawnSites.MinPlayerDistance" /> ahead that keep that distance from the player's unit and
    ///     <see cref="Spacing" /> from the <paramref name="units" />; null when none of the <see cref="Tries" /> nearest is.
    /// </summary>
    public static Vector2? Entry(IEnumerable<Vector2> ground, Vector2 player, Vector2 delivery, IReadOnlyCollection<Vector2> units,
        Func<Vector2, bool> clear)
    {
        var aim = Ahead(player, delivery, SpawnSites.MinPlayerDistance);
        return ground.Where(g => Vector2.Distance(g, player) >= SpawnSites.MinPlayerDistance && units.All(u => Vector2.Distance(g, u) >= Spacing))
            .OrderBy(g => Vector2.Distance(g, aim))
            .Take(Tries)
            .Where(clear)
            .Select(g => (Vector2?)g)
            .FirstOrDefault();
    }
}
