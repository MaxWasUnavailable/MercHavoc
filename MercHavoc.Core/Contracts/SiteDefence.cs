using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The layout of a kind of site fixture: <see cref="Rings" /> rings round the sites, the first <see cref="First" />
///     beyond the site farthest from their centre and then <see cref="Step" /> apart, each with <see cref="Directions" />
///     spots, and the least distance <see cref="Spacing" /> between two fixtures and between a fixture and a site. A fixture
///     takes the innermost ring with a spot, or with <see cref="KeepsDirection" /> the spot nearest its direction on any ring.
/// </summary>
public sealed record FixtureRings(float First, float Step, int Rings, int Directions, float Spacing, bool KeepsDirection = false);

/// <summary>
///     The spots <see cref="SiteFixtures.Spots" /> found, and for the fixtures that found none, how many of the ring spots
///     each was offered were refused for each reason (<see cref="SiteFixtures.NearSite" />, <see cref="SiteFixtures.NearFixture" />,
///     <see cref="SiteFixtures.NearAvoided" /> or the reason the ground was refused); empty when every fixture found a spot.
/// </summary>
public sealed record FixtureSpots(IReadOnlyList<Vector2> Spots, IReadOnlyDictionary<string, int> Refused)
{
    /// <summary>The refused ring spots by reason, most first, for the log: "ring spots refused: 30 off the map, 12 near a fixture".</summary>
    public string DescribeRefused() =>
        "ring spots refused: " + string.Join(", ", Refused.OrderByDescending(r => r.Value).ThenBy(r => r.Key, StringComparer.Ordinal).Select(r => $"{r.Value} {r.Key}"));
}

/// <summary>
///     The mission fixtures a protect objective places at its sites (<see cref="SiteTurrets" />,
///     <see cref="SiteArtillery" />): how many of a kind, and where around the sites.
/// </summary>
public static class SiteFixtures
{
    /// <summary>The hold a content count is for; a longer or shorter hold scales it.</summary>
    public const int ReferenceHoldSeconds = 300;

    /// <summary>The reason for a spot within the layout's spacing of a site.</summary>
    public const string NearSite = "near a site";

    /// <summary>The reason for a spot within the layout's spacing of another fixture.</summary>
    public const string NearFixture = "near a fixture";

    /// <summary>The reason for a spot within the avoid radius of a place to avoid.</summary>
    public const string NearAvoided = "near the squad";

    /// <summary>The share of the avoid radius a fixture keeps where the rings have no spot the whole radius away.</summary>
    public const float NearerAvoidShare = 0.5f;

    /// <summary>
    ///     How many fixtures <paramref name="range" /> places for <paramref name="terms" /> at <paramref name="difficulty" />:
    ///     the range scaled from its minimum at difficulty 1 to its maximum at 10, times the hold's seconds over
    ///     <see cref="ReferenceHoldSeconds" /> (a hold until cleared counts as the reference), rounded, at most
    ///     <paramref name="max" />; none without a range.
    /// </summary>
    public static int Count(IntRange? range, ProtectTerms terms, int difficulty, int max)
    {
        if (range is not { } r)
            return 0;
        var scaled = r.Min + (r.Max - r.Min) * (Math.Clamp(difficulty, 1, 10) - 1) / 9.0;
        var held = (terms.Seconds ?? ReferenceHoldSeconds) / (double)ReferenceHoldSeconds;
        return Math.Min(max, (int)Math.Round(scaled * held, MidpointRounding.AwayFromZero));
    }

    /// <summary>
    ///     Up to <paramref name="count" /> fixture spots on <paramref name="rings" /> around <paramref name="sites" />, spread
    ///     round them starting <paramref name="turn" /> (0 to 1) of the circle from the right: each fixture takes the spot
    ///     nearest its direction on the innermost ring (on any with <see cref="FixtureRings.KeepsDirection" />) that is the rings' spacing from the sites, the spots already
    ///     <paramref name="taken" /> and the other fixtures, <paramref name="avoidRadius" /> from every place to
    ///     <paramref name="avoid" /> (or, where no spot is, <see cref="NearerAvoidShare" /> of it), and whose ground
    ///     <paramref name="refuse" /> gives no reason against. Fewer when the rings run out of such spots, with the reasons
    ///     their spots were refused.
    /// </summary>
    public static FixtureSpots Spots(IReadOnlyList<Vector2> sites, int count, float turn, FixtureRings rings, IReadOnlyCollection<Vector2> taken,
        IReadOnlyCollection<Vector2> avoid, float avoidRadius, Func<Vector2, string?> refuse)
    {
        var spots = new List<Vector2>();
        var refused = new Dictionary<string, int>();
        if (sites.Count == 0 || count <= 0)
            return new FixtureSpots(spots, refused);
        var centre = SiteDrop.Centre(sites);
        var reach = sites.Max(s => Vector2.Distance(s, centre));

        string? Refusal(Vector2 spot, float radius) =>
            sites.Any(s => Vector2.Distance(s, spot) < rings.Spacing) ? NearSite
            : taken.Concat(spots).Any(s => Vector2.Distance(s, spot) < rings.Spacing) ? NearFixture
            : avoid.Any(a => Vector2.Distance(a, spot) < radius) ? NearAvoided
            : refuse(spot);

        // The first candidate refused for no reason at radius; otherwise null, with the reasons each was refused.
        Vector2? First(IReadOnlyList<Vector2> candidates, float radius, List<string> reasons)
        {
            reasons.Clear();
            foreach (var spot in candidates)
            {
                if (Refusal(spot, radius) is not { } reason)
                    return spot;
                reasons.Add(reason);
            }

            return null;
        }

        for (var fixture = 0; fixture < count; fixture++)
        {
            var direction = (turn + (double)fixture / count) * rings.Directions;
            var offsets = Enumerable.Range(0, rings.Directions).Select(step => (step + 1) / 2 * (step % 2 == 0 ? 1 : -1));
            var places = Enumerable.Range(0, rings.Rings).SelectMany(ring => offsets.Select((offset, turned) => (ring, offset, turned)));
            var candidates = (rings.KeepsDirection ? places.OrderBy(p => p.turned) : places).Select(p =>
                SiteDrop.OnRing(centre, reach + rings.First + p.ring * rings.Step, (direction + p.offset) / rings.Directions)).ToList();
            var reasons = new List<string>();
            if ((First(candidates, avoidRadius, reasons) ?? First(candidates, avoidRadius * NearerAvoidShare, reasons)) is { } found)
            {
                spots.Add(found);
                continue;
            }

            foreach (var reason in reasons)
                refused[reason] = refused.TryGetValue(reason, out var n) ? n + 1 : 1;
        }

        return new FixtureSpots(spots, refused);
    }
}

/// <summary>The game's drop-pod turrets a protect objective places at its sites as mission fixtures.</summary>
public static class SiteTurrets
{
    /// <summary>The most turrets a protect objective places.</summary>
    public const int MaxTurrets = 8;

    /// <summary>Three rings 12 units apart from 12 beyond the sites, 24 spots each; turrets 10 from the sites and each other.</summary>
    public static readonly FixtureRings Layout = new(12f, 12f, 3, 24, 10f);

    /// <summary>The least distance between a turret and where an escort stops.</summary>
    public const float EscortClearance = 20f;

    /// <summary>The reason for a spot within <see cref="EscortClearance" /> of where an escort stops.</summary>
    public const string NearEscortStop = "near the escort's stop";

    /// <summary>How many turrets <paramref name="terms" /> place at <paramref name="difficulty" /> (<see cref="SiteFixtures.Count" />).</summary>
    public static int Count(ProtectTerms terms, int difficulty) => SiteFixtures.Count(terms.Turrets, terms, difficulty, MaxTurrets);

    /// <summary>
    ///     Up to <paramref name="count" /> turret spots on the <see cref="Layout" /> (<see cref="SiteFixtures.Spots" />), clear
    ///     of where an escort stops (<paramref name="escortStop" />).
    /// </summary>
    public static FixtureSpots Spots(IReadOnlyList<Vector2> sites, int count, float turn, IReadOnlyCollection<Vector2> avoid, float avoidRadius,
        Func<Vector2, string?> refuse, Vector2? escortStop = null) =>
        SiteFixtures.Spots(sites, count, turn, Layout, [], avoid, avoidRadius,
            spot => escortStop is { } stop && Vector2.Distance(stop, spot) < EscortClearance ? NearEscortStop : refuse(spot));
}

/// <summary>
///     The normally hostile artillery pieces a protect objective places at its sites as mission fixtures on the player's
///     side. They stand beyond the turrets, at least the <see cref="Layout" />'s first ring from every site, so attackers
///     at the sites are past a piece's least firing distance.
/// </summary>
public static class SiteArtillery
{
    /// <summary>The most artillery pieces a protect objective places.</summary>
    public const int MaxArtillery = 4;

    /// <summary>Three rings 15 units apart from 40 beyond the sites, 24 spots each; pieces 20 from the sites, the turrets and each other.</summary>
    public static readonly FixtureRings Layout = new(40f, 15f, 3, 24, 20f);

    /// <summary>How many pieces <paramref name="terms" /> place at <paramref name="difficulty" /> (<see cref="SiteFixtures.Count" />).</summary>
    public static int Count(ProtectTerms terms, int difficulty) => SiteFixtures.Count(terms.Artillery, terms, difficulty, MaxArtillery);

    /// <summary>
    ///     Up to <paramref name="count" /> spots for pieces on the <see cref="Layout" />, clear of the
    ///     <paramref name="turrets" /> (<see cref="SiteFixtures.Spots" />).
    /// </summary>
    public static FixtureSpots Spots(IReadOnlyList<Vector2> sites, int count, float turn, IReadOnlyCollection<Vector2> turrets,
        IReadOnlyCollection<Vector2> avoid, float avoidRadius, Func<Vector2, string?> refuse) =>
        SiteFixtures.Spots(sites, count, turn, Layout, turrets, avoid, avoidRadius, refuse);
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
