using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     Where guns that shell protect sites stand (<see cref="ForceOrder.Shell" />): beyond the sight of whoever stays at the
///     sites, and near enough that a worn unit walks there well within the shortest hold.
/// </summary>
public static class GunLine
{
    /// <summary>The nearest guns stand to a site.</summary>
    public const float MinRange = 130f;

    /// <summary>The farthest guns stand from the site nearest them.</summary>
    public const float MaxRange = 185f;

    /// <summary>The nearest guns enter to the player's unit.</summary>
    public const float MinPlayerDistance = 110f;

    /// <summary>The longest walk from the site nearest them guns are placed at while a shorter one is left.</summary>
    public const float MaxWalk = 260f;

    /// <summary>The least distance between two batteries.</summary>
    public const float Spacing = 90f;

    // Clear spots whose walk is looked at.
    private const int Tries = 24;

    /// <summary>
    ///     The first of the <paramref name="ground" />'s points in range of the <paramref name="sites" />, apart from the
    ///     <paramref name="player" />'s unit and the other <paramref name="batteries" />, that is <paramref name="clear" /> and
    ///     at most <see cref="MaxWalk" /> by <paramref name="walk" /> (the way there from the site nearest it, null when there is
    ///     none); else the one with the shortest walk of those looked at; null without any.
    /// </summary>
    public static Vector2? Spot(IEnumerable<Vector2> ground, IReadOnlyCollection<Vector2> sites, Vector2 player,
        IReadOnlyCollection<Vector2> batteries, Func<Vector2, bool> clear, Func<Vector2, float?> walk)
    {
        if (sites.Count == 0)
            return null;
        Vector2? shortest = null;
        var least = float.MaxValue;
        foreach (var spot in ground.Where(InRange).Where(clear).Take(Tries))
        {
            if (walk(spot) is not { } way)
                continue;
            if (way <= MaxWalk)
                return spot;
            if (way < least)
                (shortest, least) = (spot, way);
        }

        return shortest;

        bool InRange(Vector2 spot) =>
            sites.Min(s => Vector2.Distance(s, spot)) is >= MinRange and <= MaxRange && Vector2.Distance(spot, player) >= MinPlayerDistance &&
            batteries.All(b => Vector2.Distance(b, spot) >= Spacing);
    }
}

/// <summary>When a gun of a battery fires at the sites.</summary>
/// <param name="entered">When it entered, in seconds.</param>
public sealed class GunFire(double entered)
{
    /// <summary>Seconds from a gun's entry to its first shell.</summary>
    public const double SetUpSeconds = 12;

    /// <summary>Seconds between a gun's shells.</summary>
    public const double IntervalSeconds = 12;

    /// <summary>Seconds a shell is in the air, its target marked on the ground.</summary>
    public const float FallSeconds = 2.5f;

    /// <summary>The share of a site's full health a shell on it takes.</summary>
    public const float SiteShare = 0.05f;

    /// <summary>The radius of a shell's blast.</summary>
    public const float Blast = 5f;

    /// <summary>How far from its site a shell may land.</summary>
    public const float Scatter = 3f;

    private double _next = entered + SetUpSeconds;

    /// <summary>True when a shell is due at <paramref name="now" />; the next one is then an interval away.</summary>
    public bool Due(double now)
    {
        if (now < _next)
            return false;
        _next = now + IntervalSeconds;
        return true;
    }
}

/// <summary>Where a drop pod lands that comes down round protect sites (<see cref="ForcePlacementKind.AroundSites" />).</summary>
public static class SitePods
{
    /// <summary>Three rings 12 units apart from 58 beyond the sites, outside the turrets', 24 spots each; pods 20 from the sites and fixtures.</summary>
    public static readonly FixtureRings Layout = new(58f, 12f, 3, 24, 20f, KeepsDirection: true);

    /// <summary>
    ///     The spot on the <see cref="Layout" /> nearest <paramref name="turn" /> (0 to 1) of the circle from the right, clear
    ///     of the <paramref name="fixtures" /> and, by twice <see cref="PodLanding.MinPlayerDistance" /> or at least once, of the
    ///     <paramref name="squad" />, whose ground <paramref name="refuse" /> gives no reason against; null without one.
    /// </summary>
    public static Vector2? Spot(IReadOnlyList<Vector2> sites, IReadOnlyCollection<Vector2> fixtures, IReadOnlyCollection<Vector2> squad, float turn,
        Func<Vector2, string?> refuse) =>
        SiteFixtures.Spots(sites, 1, turn, Layout, fixtures, squad, PodLanding.MinPlayerDistance * 2, refuse).Spots
            .Select(s => (Vector2?)s).FirstOrDefault();

    /// <summary>
    ///     The direction from the centre of the <paramref name="sites" /> a pod comes down in, as a share (0 to 1) of the circle
    ///     from the right, picked with <paramref name="random" /> (0 to 1): at least a quarter of the circle from
    ///     <paramref name="last" />, where the attackers before it entered, or any without one.
    /// </summary>
    public static float Turn(IReadOnlyList<Vector2> sites, Vector2? last, float random)
    {
        if (last is not { } entry)
            return random;
        var from = entry - SiteDrop.Centre(sites);
        var turn = Math.Atan2(from.Y, from.X) / (2 * Math.PI) + 0.25 + 0.5 * random;
        return (float)(turn - Math.Floor(turn));
    }
}
