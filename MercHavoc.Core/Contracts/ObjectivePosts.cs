using System;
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
///     but not on top of it and in sight of it, kept <see cref="SpawnSites.MinSiteDistance" /> from the guarded places
///     (standing protect sites) and <see cref="StrandedClearance" /> from stranded escort units. Around stranded units the
///     band lies farther out, from <see cref="StrandedRing" />. Places of required objectives come before those of bonus ones.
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

    // The rings closer than the band, for posts with more lines than the band's have, or a clear spot where it has none.
    private static readonly float[] Closer = [20f, 15f];

    // The distance between two rings of the band.
    private const float RingStep = (Outer - Inner) / (Rings - 1);

    /// <summary>How far posts, and the ways of patrols between them, keep from stranded escort units.</summary>
    public const float StrandedClearance = 100f;

    /// <summary>
    ///     How far the ways of patrols between posts keep from stranded escort units: the clearance and half the spread of a
    ///     squad's units round their centre.
    /// </summary>
    public const float StrandedWay = 150f;

    /// <summary>
    ///     The inner edge of the band around an objective with stranded escort units within its outer edge, and the radius
    ///     at which a patrol's way goes round stranded units: the clearance and the spread of a squad's units round its post.
    /// </summary>
    public const float StrandedRing = 180f;

    /// <summary>
    ///     The spots in the band around <paramref name="objective" />, the inner ring first, each ring starting
    ///     <paramref name="turn" /> (0 to 1) of the circle round from the right, without those within
    ///     <see cref="SpawnSites.MinSiteDistance" /> of a <paramref name="guarded" /> place or within
    ///     <see cref="StrandedClearance" /> of a <paramref name="stranded" /> escort unit; then those of two rings closer to the
    ///     objective. With a stranded unit at the objective (<see cref="IsStranded" />), the band starts at
    ///     <see cref="StrandedRing" />, as wide as ever, and there are no closer rings.
    /// </summary>
    public static IReadOnlyList<Vector2> Candidates(Vector2 objective, float turn, IReadOnlyCollection<Vector2> guarded,
        IReadOnlyCollection<Vector2>? stranded = null)
    {
        stranded ??= [];
        var spots = IsStranded(objective, stranded)
            ? Band(objective, StrandedRing, turn)
            : Band(objective, Inner, turn).Concat(Closer.SelectMany(radius => Ring(objective, radius, turn)));
        return spots
            .Where(spot => guarded.All(g => Vector2.Distance(spot, g) >= SpawnSites.MinSiteDistance))
            .Where(spot => stranded.All(s => Vector2.Distance(spot, s) >= StrandedClearance))
            .ToList();
    }

    /// <summary>True when a <paramref name="stranded" /> escort unit is within <see cref="Outer" /> of <paramref name="objective" />.</summary>
    public static bool IsStranded(Vector2 objective, IReadOnlyCollection<Vector2> stranded) =>
        stranded.Any(s => Vector2.Distance(s, objective) <= Outer);

    /// <summary>
    ///     The post among <paramref name="candidates" />: the first <paramref name="clear" /> one of those with the most
    ///     <paramref name="lines" /> of sight, from about a candidate to a spot, to the <paramref name="watched" /> spots; the
    ///     first clear one when none has any; null when none is clear.
    /// </summary>
    public static Vector2? Post(IEnumerable<Vector2> candidates, IReadOnlyCollection<Vector2> watched, Func<Vector2, Vector2, int> lines,
        Func<Vector2, bool> clear) =>
        candidates.OrderByDescending(c => watched.Sum(spot => lines(c, spot))).Where(clear).Cast<Vector2?>().FirstOrDefault();

    /// <summary>
    ///     The <paramref name="points" /> a post can stand on away from the band: those at least
    ///     <see cref="SpawnSites.MinSiteDistance" /> from every <paramref name="guarded" /> place and
    ///     <see cref="StrandedRing" /> from every <paramref name="stranded" /> escort unit.
    /// </summary>
    public static IEnumerable<Vector2> Clear(IEnumerable<Vector2> points, IReadOnlyCollection<Vector2> guarded, IReadOnlyCollection<Vector2> stranded) =>
        points.Where(p => guarded.All(g => Vector2.Distance(p, g) >= SpawnSites.MinSiteDistance) &&
                          stranded.All(s => Vector2.Distance(p, s) >= StrandedRing));

    /// <summary>
    ///     The posts a squad holding while escort units are stranded can take, its lead standing at <paramref name="at" />:
    ///     <paramref name="at" /> itself when it lies <see cref="StrandedRing" /> from every <paramref name="stranded" /> unit;
    ///     else the spots of the band beyond <see cref="StrandedRing" /> round the stranded unit nearest it, nearest
    ///     <paramref name="at" /> first, then the <paramref name="defendPoints" />, nearest first, each of them
    ///     <see cref="Clear" />.
    /// </summary>
    public static IReadOnlyList<Vector2> Holds(Vector2 at, IEnumerable<Vector2> defendPoints, IReadOnlyCollection<Vector2> guarded,
        IReadOnlyCollection<Vector2> stranded)
    {
        if (stranded.All(s => Vector2.Distance(at, s) >= StrandedRing))
            return [at];
        var unit = stranded.OrderBy(s => Vector2.Distance(s, at)).First();
        var away = at - unit;
        var turn = Math.Atan2(away.Y, away.X) / (2 * Math.PI);
        return Clear(Band(unit, StrandedRing + RingStep, turn), guarded, stranded).OrderBy(s => Vector2.Distance(s, at))
            .Concat(Clear(defendPoints, guarded, stranded).OrderBy(p => Vector2.Distance(p, at)))
            .ToList();
    }

    /// <summary>
    ///     True when a squad can enter the map at <paramref name="post" />: at least <see cref="SpawnSites.MinPlayerDistance" />
    ///     from the player's unit (<paramref name="player" />, null when it isn't in the scene), as the game's spawn points keep.
    /// </summary>
    public static bool CanEnter(Vector2 post, Vector2? player) => player is not { } at || Vector2.Distance(post, at) >= SpawnSites.MinPlayerDistance;

    // The spots of a band Outer - Inner wide round centre from inner out, the inner ring first, each ring starting turn (a
    // share of the circle) round from the right.
    private static IEnumerable<Vector2> Band(Vector2 centre, float inner, double turn) =>
        Enumerable.Range(0, Rings).SelectMany(ring => Ring(centre, inner + ring * RingStep, turn));

    // The spots of a ring round centre, starting turn (a share of the circle) round from the right.
    private static IEnumerable<Vector2> Ring(Vector2 centre, float radius, double turn) =>
        Enumerable.Range(0, Directions).Select(direction => SiteDrop.OnRing(centre, radius, turn + (double)direction / Directions));

    /// <summary>
    ///     The places guards spread over from the <paramref name="spots" /> of the contract's objectives, those of required
    ///     objectives first and otherwise in order: each spot joins the first anchor whose first spot lies within
    ///     <see cref="Outer" /> of it, else starts one.
    /// </summary>
    public static IReadOnlyList<GuardAnchor> Anchors(IReadOnlyList<GuardSpot> spots)
    {
        var groups = new List<List<GuardSpot>>();
        foreach (var spot in spots.OrderByDescending(s => s.Required))
        {
            var group = groups.FirstOrDefault(g => Vector2.Distance(g[0].Position, spot.Position) <= Outer);
            if (group == null)
                groups.Add([spot]);
            else
                group.Add(spot);
        }

        return groups.Select(g => new GuardAnchor(g)).ToList();
    }

    /// <summary>
    ///     The index of the anchor the next guard takes, given the guards each holds (<paramref name="load" />): a required
    ///     one without a guard before the others; among those, one with an objective the fewest guards hold (summed over its
    ///     anchors), then the one with the fewest guards, then the first.
    /// </summary>
    public static int Least(IReadOnlyList<GuardAnchor> anchors, IReadOnlyList<int> load)
    {
        var guarded = anchors.SelectMany((a, i) => a.Objectives.Select(o => (Objective: o, Load: load[i])))
            .GroupBy(o => o.Objective)
            .ToDictionary(g => g.Key, g => g.Sum(o => o.Load));
        return Enumerable.Range(0, anchors.Count)
            .OrderByDescending(i => anchors[i].Required && load[i] == 0)
            .ThenBy(i => anchors[i].Objectives.Min(o => guarded[o]))
            .ThenBy(i => load[i])
            .ThenBy(i => i)
            .First();
    }
}

/// <summary>A spot of an objective guards hold.</summary>
/// <param name="Objective">The objective's id.</param>
/// <param name="Position">Where it is.</param>
/// <param name="Required">True for a spot the contract can't be completed without.</param>
public readonly record struct GuardSpot(string Objective, Vector2 Position, bool Required);

/// <summary>A place guards hold: nearby <paramref name="spots" /> (at least one) of the contract's objectives.</summary>
public sealed class GuardAnchor(IReadOnlyList<GuardSpot> spots)
{
    /// <summary>True when a spot in it is required.</summary>
    public bool Required { get; } = spots.Any(s => s.Required);

    /// <summary>The spots its guards watch: the required ones, or all of them without one.</summary>
    public IReadOnlyList<Vector2> Watched { get; } =
        spots.Where(s => s.Required || !spots.Any(other => other.Required)).Select(s => s.Position).ToList();

    /// <summary>Where it is: the centre of the watched spots.</summary>
    public Vector2 Position => Watched.Aggregate(Vector2.Zero, (sum, s) => sum + s) / Watched.Count;

    /// <summary>The ids of the objectives with spots in it.</summary>
    public IReadOnlyList<string> Objectives { get; } = spots.Select(s => s.Objective).Distinct().ToList();
}

/// <summary>
///     A patrol's route (<see cref="ForceOrder.Patrol" />): posts visited in turn and then again from the first, with ways round
///     stranded escort units where a leg between two posts would pass within <see cref="GuardPosts.StrandedWay" /> of
///     one. The squad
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

    // The largest turn between two points of a way round a stranded unit: an eighth of a circle.
    private const double RoundStep = Math.PI / 4;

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
    ///     and going on to the nearest post not yet visited. A leg, the one back to the first post included, that passes
    ///     within <see cref="GuardPosts.StrandedWay" /> of a <paramref name="stranded" /> escort unit goes round it
    ///     instead, through points on the circle of <see cref="GuardPosts.StrandedRing" /> round it, the shorter way and at
    ///     most an eighth of a turn apart, and each part of that way goes round the other units it passes the same way.
    /// </summary>
    public static PatrolRoute Through(IReadOnlyList<Vector2> posts, Vector2 from, IReadOnlyCollection<Vector2>? stranded = null)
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

        return new PatrolRoute(stranded is { Count: > 0 } ? RoundStranded(points, stranded) : points);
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

    // The loop through points, with each leg that passes within the way distance of stranded units taken round them.
    private static List<Vector2> RoundStranded(IReadOnlyList<Vector2> loop, IReadOnlyCollection<Vector2> stranded)
    {
        var points = new List<Vector2>();
        for (var i = 0; i < loop.Count; i++)
        {
            points.Add(loop[i]);
            points.AddRange(Round(loop[i], loop[(i + 1) % loop.Count], stranded.ToList()));
        }

        return points;
    }

    // The points between from and to of a way round the units of left it passes within the way distance of: round the one
    // nearest the way, then each part of that way round the others. Each unit is gone round at most once.
    private static List<Vector2> Round(Vector2 from, Vector2 to, List<Vector2> left)
    {
        var passed = left.Where(s => Distance(from, to, s) < GuardPosts.StrandedWay).ToList();
        if (passed.Count == 0)
            return [];
        var unit = passed.OrderBy(s => Distance(from, to, s)).First();
        var others = left.Where(s => s != unit).ToList();
        var way = new List<Vector2>();
        var at = from;
        foreach (var point in Arc(from, to, unit))
        {
            way.AddRange(Round(at, point, others));
            way.Add(point);
            at = point;
        }

        way.AddRange(Round(at, to, others));
        return way;
    }

    // The points on the stranded ring round unit between the directions of from and to, the shorter way and at most an
    // eighth of a turn apart.
    private static IEnumerable<Vector2> Arc(Vector2 from, Vector2 to, Vector2 unit)
    {
        var start = Math.Atan2(from.Y - unit.Y, from.X - unit.X);
        var turn = Math.Atan2(to.Y - unit.Y, to.X - unit.X) - start;
        if (turn > Math.PI)
            turn -= 2 * Math.PI;
        else if (turn <= -Math.PI)
            turn += 2 * Math.PI;
        var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(turn) / RoundStep));
        for (var step = 1; step < steps; step++)
        {
            var angle = start + turn * step / steps;
            yield return unit + GuardPosts.StrandedRing * new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
        }
    }

    // The distance from point to the segment from a to b.
    private static float Distance(Vector2 a, Vector2 b, Vector2 point)
    {
        var along = b - a;
        var length = along.LengthSquared();
        var share = length == 0 ? 0 : Math.Clamp(Vector2.Dot(point - a, along) / length, 0f, 1f);
        return Vector2.Distance(point, a + along * share);
    }

    private void Next(double time)
    {
        Index = (Index + 1) % Points.Count;
        _arrived = null;
        _best = float.MaxValue;
        _progressed = time;
    }
}
