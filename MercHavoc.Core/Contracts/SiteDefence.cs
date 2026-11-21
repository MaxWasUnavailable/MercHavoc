using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The turrets a protect objective places at its sites as mission fixtures: how many, and where around the sites.
/// </summary>
public static class SiteTurrets
{
    /// <summary>The most turrets a protect objective places.</summary>
    public const int MaxTurrets = 8;

    /// <summary>The hold the content's turret count is for; a longer or shorter hold scales it.</summary>
    public const int ReferenceHoldSeconds = 300;

    /// <summary>The least distance between two turrets, and between a turret and a site.</summary>
    public const float Spacing = 10f;

    /// <summary>The distance between the rings of turret spots, the first one beyond the site farthest from the sites' centre.</summary>
    public const float Ring = 12f;

    /// <summary>The number of rings of turret spots.</summary>
    public const int Rings = 3;

    /// <summary>The number of spots on a ring.</summary>
    public const int Directions = 24;

    /// <summary>
    ///     How many turrets <paramref name="terms" /> place at <paramref name="difficulty" />: its range scaled from its
    ///     minimum at difficulty 1 to its maximum at 10, times the hold's seconds over <see cref="ReferenceHoldSeconds" />
    ///     (a hold until cleared counts as the reference), rounded, at most <see cref="MaxTurrets" />.
    /// </summary>
    public static int Count(ProtectTerms terms, int difficulty)
    {
        if (terms.Turrets is not { } turrets)
            return 0;
        var scaled = turrets.Min + (turrets.Max - turrets.Min) * (Math.Clamp(difficulty, 1, 10) - 1) / 9.0;
        var held = (terms.Seconds ?? ReferenceHoldSeconds) / (double)ReferenceHoldSeconds;
        return Math.Min(MaxTurrets, (int)Math.Round(scaled * held, MidpointRounding.AwayFromZero));
    }

    /// <summary>
    ///     Up to <paramref name="count" /> turret spots around <paramref name="sites" />, spread round them starting
    ///     <paramref name="turn" /> (0 to 1) of the circle from the right: each turret takes the spot nearest its direction
    ///     on the innermost ring that is <paramref name="usable" />, <see cref="Spacing" /> from the sites and the other
    ///     turrets and <paramref name="avoidRadius" /> from every place to <paramref name="avoid" />. Fewer when the rings
    ///     run out of such spots.
    /// </summary>
    public static IReadOnlyList<Vector2> Spots(IReadOnlyList<Vector2> sites, int count, float turn, IReadOnlyCollection<Vector2> avoid, float avoidRadius,
        Func<Vector2, bool> usable)
    {
        var spots = new List<Vector2>();
        if (sites.Count == 0 || count <= 0)
            return spots;
        var centre = SiteDrop.Centre(sites);
        var reach = sites.Max(s => Vector2.Distance(s, centre));

        bool Fits(Vector2 spot) =>
            sites.Concat(spots).All(s => Vector2.Distance(s, spot) >= Spacing) && avoid.All(a => Vector2.Distance(a, spot) >= avoidRadius) && usable(spot);

        for (var turret = 0; turret < count; turret++)
        {
            var direction = (turn + (double)turret / count) * Directions;
            var offsets = Enumerable.Range(0, Directions).Select(step => (step + 1) / 2 * (step % 2 == 0 ? 1 : -1));
            var candidates = Enumerable.Range(1, Rings).SelectMany(ring => offsets.Select(offset =>
                SiteDrop.OnRing(centre, reach + ring * Ring, (direction + offset) / Directions)));
            foreach (var spot in candidates)
            {
                if (!Fits(spot))
                    continue;
                spots.Add(spot);
                break;
            }
        }

        return spots;
    }
}

/// <summary>
///     Where the squad drops in a contract that defends sites: spots on rings around the sites, beside them and clear of
///     them, nearest first.
/// </summary>
public static class SiteDrop
{
    /// <summary>The least distance between the drop and a site.</summary>
    public const float Clearance = 25f;

    /// <summary>The distance between the rings of spots.</summary>
    public const float Step = 10f;

    /// <summary>The number of rings of spots.</summary>
    public const int Rings = 3;

    /// <summary>The number of spots on a ring.</summary>
    public const int Directions = 12;

    /// <summary>
    ///     The spots the squad may drop on around <paramref name="sites" />, nearest the sites first: rings
    ///     <see cref="Clearance" /> beyond the site farthest from their centre and then <see cref="Step" /> apart, each
    ///     starting <paramref name="turn" /> (0 to 1) of the circle round from the right.
    /// </summary>
    public static IReadOnlyList<Vector2> Candidates(IReadOnlyList<Vector2> sites, float turn)
    {
        var centre = Centre(sites);
        var reach = sites.Count == 0 ? 0f : sites.Max(s => Vector2.Distance(s, centre));
        return Enumerable.Range(0, Rings).SelectMany(ring => Enumerable.Range(0, Directions).Select(direction =>
            OnRing(centre, reach + Clearance + ring * Step, turn + (double)direction / Directions))).ToList();
    }

    /// <summary>The centre of <paramref name="sites" />; the origin when there are none.</summary>
    public static Vector2 Centre(IReadOnlyList<Vector2> sites) =>
        sites.Count == 0 ? Vector2.Zero : sites.Aggregate(Vector2.Zero, (sum, s) => sum + s) / sites.Count;

    internal static Vector2 OnRing(Vector2 centre, float radius, double turn)
    {
        var angle = turn * 2 * Math.PI;
        return centre + radius * new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
    }
}
