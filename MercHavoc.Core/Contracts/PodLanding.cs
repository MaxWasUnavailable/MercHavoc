using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     Where a force's drop pod (<see cref="ForceEntry.Pod" />) may land near a place: the place itself, then
///     <see cref="Rings" /> rings of <see cref="Directions" /> spots around it, <see cref="Step" /> apart, leaving out the
///     spots within <see cref="MinPlayerDistance" /> of the player's unit. A pod is seen coming down, so it lands in the
///     player's view, well within the game's spawn distance (<see cref="SpawnSites.MinPlayerDistance" />).
/// </summary>
public static class PodLanding
{
    /// <summary>The closest a pod lands to the player's unit.</summary>
    public const float MinPlayerDistance = 30f;

    /// <summary>The distance between the rings of spots.</summary>
    public const float Step = 12f;

    /// <summary>The number of rings around the place.</summary>
    public const int Rings = 4;

    /// <summary>The number of spots on a ring.</summary>
    public const int Directions = 12;

    /// <summary>The farthest a spot lies from the place.</summary>
    public const float Reach = Step * Rings;

    /// <summary>
    ///     The spots near <paramref name="anchor" /> a pod may land on, nearest it first, clear of the player's unit at
    ///     <paramref name="player" />. Each ring starts <paramref name="turn" /> (0 to 1) of the circle round from the
    ///     anchor's right, so pods don't always take the same side.
    /// </summary>
    public static IReadOnlyList<Vector2> Candidates(Vector2 anchor, Vector2 player, float turn)
    {
        var rings = Enumerable.Range(1, Rings).SelectMany(ring => Enumerable.Range(0, Directions).Select(direction =>
        {
            var angle = (turn + (double)direction / Directions) * 2 * Math.PI;
            return anchor + ring * Step * new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
        }));
        return new[] { anchor }.Concat(rings).Where(spot => Vector2.Distance(spot, player) >= MinPlayerDistance).ToList();
    }
}
