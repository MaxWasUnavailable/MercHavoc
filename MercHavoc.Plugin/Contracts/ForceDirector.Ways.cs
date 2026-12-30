using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Squads;
using Pathfinding;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The ways assaulting squads take to protect sites, for testing: which way in to the sites a squad's path takes from
///     each place it may enter at, and how the ways in follow each other over a contract.
/// </summary>
internal sealed partial class ForceDirector
{
    // How many contracts the report draws the entries of.
    private const int ContractsDrawn = 50;

    // The groups of the first squad and of each after it, and the squads after it, in a drawn contract.
    private const int FirstGroups = 3;
    private const int NextGroups = 2;
    private const int NextSquads = 6;

    // How far beyond the sites, and from their centre at least, a way in is told by, and how far apart two of them lie at least.
    private const float WayEdge = 10f;
    private const float MinWayEdge = 45f;
    private const float WayGap = 30f;

    /// <summary>
    ///     The ways in to <paramref name="sites" /> (the standing protect sites when empty), per A* grid: the share of the
    ///     squads of drawn contracts that take each, and how often a contract's first squads all take the same one.
    /// </summary>
    public static string Ways(IReadOnlyList<Vector2> sites) => _field?.Ways(sites) ?? "No contract force is being fielded";

    private sealed partial class Field
    {
        public string Ways(IReadOnlyList<Vector2> given)
        {
            var sites = given.Count > 0 ? given : ProtectTarget.StandingSites().ToList();
            if (sites.Count == 0 || AstarPath.active == null)
                return "No protect site";
            var centre = ToUnity(SiteDrop.Centre(sites.Select(ScenePlaces.ToVector).ToList()));
            var (sectors, waves) = Sites();
            var lines = new List<string> { $"sites {string.Join(" ", sites.Select(At))}, centre {At(centre)}, player {(PlayerUnit.Position() is { } p ? At(p) : "none")}" };
            var ground = Enumerable.Range(0, ContractsDrawn).Select(_ => OverGround(sectors, waves.Count > 0 ? waves : sectors, sites)).ToList();
            lines.AddRange(Ways("ground", ground, sites));
            if (PodStrike.Find() is { } pods)
                lines.AddRange(Ways("pods", Enumerable.Range(0, ContractsDrawn).Select(_ => InPods(sectors, pods, sites)).ToList(), sites));
            return string.Join("\n", lines);
        }

        // The entries of a contract whose squads all enter over the ground: the first over the sectors, the rest over next.
        private static List<Vector2> OverGround(IReadOnlyList<Site> sectors, IReadOnlyList<Site> next, IReadOnlyList<Vector2> sites)
        {
            var load = new Dictionary<int, int>();
            return Enumerable.Range(0, NextSquads + 1).Select(squad => Drawn(squad == 0 ? sectors : next, load, squad == 0 ? FirstGroups : NextGroups, sites))
                .OfType<Vector2>().ToList();
        }

        // The entries of a contract whose first squad enters over the sectors and the rest in pods round the sites.
        private List<Vector2> InPods(IReadOnlyList<Site> sectors, PodStrike pods, IReadOnlyList<Vector2> sites)
        {
            var entries = new List<Vector2>();
            if (Drawn(sectors, new Dictionary<int, int>(), FirstGroups, sites) is { } first)
                entries.Add(first);
            for (var squad = 0; squad < NextSquads; squad++)
                if (SpotAroundSites(pods, pods.Clearance(1f, 6f), sites, entries.Count > 0 ? entries[entries.Count - 1] : null) is { } spot)
                    entries.Add(spot);
            return entries;
        }

        private static Vector2? Drawn(IReadOnlyList<Site> from, Dictionary<int, int> load, int groups, IReadOnlyList<Vector2> sites)
        {
            if (from.Count == 0)
                return null;
            var player = PlayerUnit.Position() is { } at ? ToVector(at) : new System.Numerics.Vector2(float.MaxValue, float.MaxValue);
            var site = from[SpawnSites.Spread(Positions(from), player, load, n => Random.Range(0, n), sites.Select(ScenePlaces.ToVector).ToList(),
                SpawnSites.MinAssaultPlayerDistance)];
            load[site.Key] = (load.TryGetValue(site.Key, out var before) ? before : 0) + groups;
            return site.Point.transform.position;
        }

        private static IEnumerable<string> Ways(string kind, IReadOnlyList<List<Vector2>> contracts, IReadOnlyList<Vector2> sites)
        {
            var entries = contracts.SelectMany(c => c).Distinct().ToList();
            yield return $"{kind}: {entries.Count} place(s) entered at{(entries.Count > 12 ? "" : $" {string.Join(" ", entries.Select(At))}")}";
            for (var grid = 0; grid < AstarPath.active.data.graphs.Length; grid++)
            {
                if (AstarPath.active.data.graphs[grid] == null)
                    continue;
                var ways = new List<Vector2>();
                var taken = entries.ToDictionary(e => e, e => Way(ways, WayIn(e, sites, grid) ?? Vector2.zero));
                var squads = contracts.SelectMany(c => c).Select(e => taken[e]).ToList();
                var shares = squads.GroupBy(w => w).OrderByDescending(w => w.Count()).Select(w => $"{At(ways[w.Key])} {100f * w.Count() / squads.Count:0}%");
                yield return $"  grid {grid}: {string.Join(", ", shares)}; one way in for the first 2 {OneWay(2)}, first 3 {OneWay(3)}, first 4 {OneWay(4)}, all {OneWay(int.MaxValue)}";

                string OneWay(int first) => $"{100f * contracts.Count(c => c.Take(first).Select(e => taken[e]).Distinct().Count() == 1) / contracts.Count:0}%";
            }
        }

        // The index of the way in at a place among the known ones, which it joins when it is none of them.
        private static int Way(List<Vector2> ways, Vector2 at)
        {
            var known = ways.FindIndex(w => Vector2.Distance(w, at) < WayGap);
            if (known >= 0)
                return known;
            ways.Add(at);
            return ways.Count - 1;
        }

        // Where the way from an entry to the site nearest it, chosen again on the way as assaulting squads do, comes within
        // the sites' edge; null without a way.
        private static Vector2? WayIn(Vector2 from, IReadOnlyList<Vector2> sites, int grid)
        {
            var centre = ToUnity(SiteDrop.Centre(sites.Select(ScenePlaces.ToVector).ToList()));
            var edge = Mathf.Max(sites.Max(s => Vector2.Distance(s, centre)) + WayEdge, MinWayEdge);
            for (var turn = 0; turn < 8; turn++)
            {
                var target = Closest(sites, from);
                var path = ABPath.Construct(from, target);
                path.traversalConstraint.graphMask = GraphMask.FromGraphIndex((uint)grid);
                AstarPath.StartPath(path);
                path.BlockUntilCalculated();
                if (path.error)
                    return null;
                var next = path.vectorPath.Select(p => (Vector2)p).Cast<Vector2?>()
                    .FirstOrDefault(p => Vector2.Distance(p!.Value, centre) <= edge || Closest(sites, p.Value) != target);
                if (next is not { } at || Vector2.Distance(at, centre) <= edge)
                    return next;
                from = at;
            }

            return null;
        }

        private static string At(Vector2 at) => $"({at.x:0},{at.y:0})";
    }
}
