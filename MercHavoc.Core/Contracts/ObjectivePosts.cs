using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>How near the enemies are to an objective's place.</summary>
/// <param name="Nearest">The distance to the nearest enemy; null when there is none.</param>
/// <param name="Within">The enemies within the radius it was measured with.</param>
public readonly record struct ObjectiveContest(float? Nearest, int Within)
{
    /// <summary>The radius within which an enemy contests an objective: about the reach of the enemies' longer weapons.</summary>
    public const float Radius = 80f;

    /// <summary>True when an enemy is within the radius.</summary>
    public bool Contested => Within > 0;

    /// <summary>How near <paramref name="enemies" /> are to <paramref name="place" />, counting those within <paramref name="radius" />.</summary>
    public static ObjectiveContest Of(Vector2 place, IEnumerable<Vector2> enemies, float radius = Radius)
    {
        var distances = enemies.Select(e => Vector2.Distance(e, place)).ToList();
        return new ObjectiveContest(distances.Count == 0 ? null : distances.Min(), distances.Count(d => d <= radius));
    }
}

/// <summary>
///     Where a force's guarding and patrolling squads stand around the contract's objectives
///     (<see cref="ForceOrder.Guard" />, <see cref="ForceOrder.Patrol" />): spots in a band around an objective, near it
///     but not on top of it, kept <see cref="SpawnSites.MinSiteDistance" /> from the guarded places (standing protect sites).
/// </summary>
public static class GuardPosts
{
    /// <summary>The inner edge of the band.</summary>
    public const float Inner = 30f;

    /// <summary>The outer edge of the band.</summary>
    public const float Outer = 60f;

    /// <summary>The number of rings of spots, from the inner edge to the outer.</summary>
    public const int Rings = 3;

    /// <summary>The number of spots on a ring.</summary>
    public const int Directions = 12;

    /// <summary>
    ///     The spots in the band around <paramref name="objective" />, the inner ring first, each ring starting
    ///     <paramref name="turn" /> (0 to 1) of the circle round from the right, without those within
    ///     <see cref="SpawnSites.MinSiteDistance" /> of a <paramref name="guarded" /> place.
    /// </summary>
    public static IReadOnlyList<Vector2> Candidates(Vector2 objective, float turn, IReadOnlyCollection<Vector2> guarded) =>
        Enumerable.Range(0, Rings)
            .SelectMany(ring => Enumerable.Range(0, Directions).Select(direction =>
                SiteDrop.OnRing(objective, Inner + ring * (Outer - Inner) / (Rings - 1), turn + (double)direction / Directions)))
            .Where(spot => guarded.All(g => Vector2.Distance(spot, g) >= SpawnSites.MinSiteDistance))
            .ToList();

    /// <summary>
    ///     True when a squad can enter the map at <paramref name="post" />: at least <see cref="SpawnSites.MinPlayerDistance" />
    ///     from the player's unit (<paramref name="player" />, null when it isn't in the scene), as the game's spawn points keep.
    /// </summary>
    public static bool CanEnter(Vector2 post, Vector2? player) => player is not { } at || Vector2.Distance(post, at) >= SpawnSites.MinPlayerDistance;

    /// <summary>
    ///     The places guards spread over from the <paramref name="spots" /> of the contract's objectives (an objective's
    ///     id and a spot of it, in order): each spot joins the first anchor whose first spot lies within
    ///     <see cref="Outer" /> of it, else starts one; an anchor lies at the centre of its spots.
    /// </summary>
    public static IReadOnlyList<GuardAnchor> Anchors(IReadOnlyList<(string Objective, Vector2 Spot)> spots)
    {
        var groups = new List<List<(string Objective, Vector2 Spot)>>();
        foreach (var spot in spots)
        {
            var group = groups.FirstOrDefault(g => Vector2.Distance(g[0].Spot, spot.Spot) <= Outer);
            if (group == null)
                groups.Add([spot]);
            else
                group.Add(spot);
        }

        return groups.Select(g => new GuardAnchor(g.Aggregate(Vector2.Zero, (sum, s) => sum + s.Spot) / g.Count,
            g.Select(s => s.Objective).Distinct().ToList())).ToList();
    }

    /// <summary>
    ///     The index of the anchor the next guard takes, given the guards each holds (<paramref name="load" />): one with an
    ///     objective the fewest guards hold (summed over its anchors), then the one of those with the fewest guards, then
    ///     the first.
    /// </summary>
    public static int Least(IReadOnlyList<GuardAnchor> anchors, IReadOnlyList<int> load)
    {
        var guarded = anchors.SelectMany((a, i) => a.Objectives.Select(o => (Objective: o, Load: load[i])))
            .GroupBy(o => o.Objective)
            .ToDictionary(g => g.Key, g => g.Sum(o => o.Load));
        return Enumerable.Range(0, anchors.Count)
            .OrderBy(i => anchors[i].Objectives.Min(o => guarded[o]))
            .ThenBy(i => load[i])
            .ThenBy(i => i)
            .First();
    }
}

/// <summary>A place guards hold: the centre of nearby spots of the contract's objectives, and those objectives.</summary>
public sealed class GuardAnchor(Vector2 position, IReadOnlyList<string> objectives)
{
    /// <summary>Where it is.</summary>
    public Vector2 Position { get; } = position;

    /// <summary>The ids of the objectives with spots in it.</summary>
    public IReadOnlyList<string> Objectives { get; } = objectives;
}

/// <summary>
///     A patrol's route (<see cref="ForceOrder.Patrol" />): posts visited in turn and then again from the first. The squad
///     moves on once it has stood <see cref="DwellSeconds" /> within <see cref="Arrival" /> of its post, or when it has
///     come no <see cref="Progress" /> closer to it for <see cref="StuckSeconds" />; while it is engaged it keeps its post.
/// </summary>
public sealed class PatrolRoute
{
    /// <summary>How near its post the squad counts as there.</summary>
    public const float Arrival = 25f;

    /// <summary>Seconds the squad stays at a post.</summary>
    public const double DwellSeconds = 8;

    /// <summary>Seconds without progress toward its post after which the squad moves on to the next.</summary>
    public const double StuckSeconds = 30;

    /// <summary>How much closer to its post the squad must come to count as progress.</summary>
    public const float Progress = 5f;

    /// <summary>How near an opponent must be to the squad for it to count as engaged.</summary>
    public const float EngageRange = 120f;

    private double? _arrived;
    private float _best = float.MaxValue;
    private double? _progressed;

    private PatrolRoute(IReadOnlyList<Vector2> points) => Points = points;

    /// <summary>The posts in the order they are visited.</summary>
    public IReadOnlyList<Vector2> Points { get; }

    /// <summary>The index of the post the squad heads for or stands at.</summary>
    public int Index { get; private set; }

    /// <summary>The post the squad heads for or stands at.</summary>
    public Vector2 Current => Points[Index];

    /// <summary>
    ///     A route through <paramref name="posts" /> (at least one), starting at the post nearest <paramref name="from" />
    ///     and going on to the nearest post not yet visited.
    /// </summary>
    public static PatrolRoute Through(IReadOnlyList<Vector2> posts, Vector2 from)
    {
        var left = posts.ToList();
        var points = new List<Vector2>();
        var at = from;
        while (left.Count > 0)
        {
            var next = left.OrderBy(p => Vector2.Distance(p, at)).First();
            left.Remove(next);
            points.Add(next);
            at = next;
        }

        return new PatrolRoute(points);
    }

    /// <summary>
    ///     The post the squad heads for, given where it is (<paramref name="at" />), the mission time
    ///     (<paramref name="time" />, in seconds) and whether it is <paramref name="engaged" />.
    /// </summary>
    public Vector2 Step(Vector2 at, double time, bool engaged)
    {
        var distance = Vector2.Distance(at, Current);
        _progressed ??= time;
        if (engaged)
        {
            _progressed = time;
            if (_arrived != null)
                _arrived = time;
            return Current;
        }

        if (distance <= Arrival)
        {
            _arrived ??= time;
            if (time - _arrived >= DwellSeconds)
                Next(time);
            return Current;
        }

        if (distance < _best - Progress)
        {
            _best = distance;
            _progressed = time;
        }
        else if (time - _progressed >= StuckSeconds)
        {
            Next(time);
        }

        return Current;
    }

    private void Next(double time)
    {
        Index = (Index + 1) % Points.Count;
        _arrived = null;
        _best = float.MaxValue;
        _progressed = time;
    }
}
