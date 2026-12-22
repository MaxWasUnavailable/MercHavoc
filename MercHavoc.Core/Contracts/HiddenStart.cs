using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     A duel's start: the squad's spots, and the index of the spawn site they stand round; null when they stand round a
///     point of the map's ground.
/// </summary>
public readonly record struct HiddenSpots(IReadOnlyList<Vector2> Spots, int? Site);

/// <summary>
///     Where a duel's opposing squad starts: a spot for each of its units, clear, apart from each other and out of sight of
///     the player's unit and every squadmate. The squad stands round one of the map's spawn sites, at least
///     <see cref="SpawnSites.MinPlayerDistance" /> from the player's whole side; where no site offers such spots, round the
///     point of the map's ground that comes nearest that distance.
/// </summary>
public static class HiddenStart
{
    /// <summary>The rings of spots round a place, a squad's spacing apart.</summary>
    public const int Rings = 3;

    /// <summary>The number of spots on a ring.</summary>
    public const int Directions = 8;

    /// <summary>The most points of the ground a squad is lined up round, as each may ask for many spots to be checked.</summary>
    public const int GroundTries = 20;

    /// <summary>
    ///     The spots of <paramref name="units" /> units at least <paramref name="spacing" /> apart, or null when no place
    ///     has enough of them. The site is picked with <paramref name="random" /> (a number from 0 below its argument).
    /// </summary>
    /// <param name="sites">The map's spawn sites.</param>
    /// <param name="ground">Points spread over the map's ground.</param>
    /// <param name="squad">Where the player's unit and the squadmates stand.</param>
    /// <param name="units">How many units start.</param>
    /// <param name="spacing">The least distance between two of them.</param>
    /// <param name="clear">True for a spot a unit can stand on and leave; asked only for spots out of sight, as it is slow.</param>
    /// <param name="sees">True when nothing blocks the line between two spots.</param>
    /// <param name="random">The draw of the site.</param>
    public static HiddenSpots? Pick(IReadOnlyList<Vector2> sites, IReadOnlyList<Vector2> ground, IReadOnlyList<Vector2> squad, int units,
        float spacing, Func<Vector2, bool> clear, Func<Vector2, Vector2, bool> sees, Func<int, int> random)
    {
        float Away(Vector2 spot) => squad.Count == 0 ? float.MaxValue : squad.Min(s => Vector2.Distance(s, spot));
        bool Unseen(Vector2 spot) => !squad.Any(s => sees(spot, s));
        bool Hidden(Vector2 spot) => Unseen(spot) && clear(spot);

        var away = sites.Where(s => Away(s) >= SpawnSites.MinPlayerDistance).ToList();
        while (away.Count > 0)
        {
            var site = away[random(away.Count)];
            if (LineUp(site, units, spacing, Hidden) is { } spots)
                return new HiddenSpots(spots, sites.ToList().IndexOf(site));
            away.Remove(site);
        }

        return ground.OrderBy(g => Math.Abs(Away(g) - SpawnSites.MinPlayerDistance))
            .Where(Unseen)
            .Take(GroundTries)
            .Select(g => LineUp(g, units, spacing, Hidden))
            .Where(spots => spots != null)
            .Select(spots => (HiddenSpots?)new HiddenSpots(spots!, null))
            .FirstOrDefault();
    }

    // The first spots of the place and the rings round it that are hidden and apart from each other; null for too few.
    private static IReadOnlyList<Vector2>? LineUp(Vector2 place, int units, float spacing, Func<Vector2, bool> hidden)
    {
        var spots = new List<Vector2>();
        foreach (var spot in Round(place, spacing))
        {
            if (spots.Count == units)
                break;
            if (spots.All(s => Vector2.Distance(s, spot) >= spacing) && hidden(spot))
                spots.Add(spot);
        }

        return spots.Count == units ? spots : null;
    }

    private static IEnumerable<Vector2> Round(Vector2 place, float spacing) =>
        Enumerable.Range(1, Rings).SelectMany(ring => Enumerable.Range(0, Directions).Select(direction =>
        {
            var angle = direction * 2 * Math.PI / Directions;
            return place + ring * spacing * new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
        })).Prepend(place);
}
