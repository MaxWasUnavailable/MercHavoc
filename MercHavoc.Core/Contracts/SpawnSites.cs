using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>A place a force's group can spawn at.</summary>
/// <param name="Group">The sector or area it belongs to, for spreading groups over them.</param>
/// <param name="Position">Its map position.</param>
/// <param name="Holds">
///     Where a group spawned there goes to hold (the defend points of the sector a defending group joins); none when it
///     doesn't hold a place.
/// </param>
public readonly record struct SpawnSite(int Group, Vector2 Position, IReadOnlyList<Vector2>? Holds = null);

/// <summary>
///     Picking where a force's group spawns. Sites within <see cref="MinPlayerDistance" /> of the player's unit
///     (<see cref="MinAssaultPlayerDistance" /> for a group assaulting a defence) are used only when no other is left, and
///     then the one farthest from it. Sites within <see cref="MinSiteDistance" /> of a guarded place (a protect objective's
///     standing site), or whose holds are, are used only when no site away from the player's unit keeps clear: the holds are
///     let go first, then the one farthest from the guarded places is used.
/// </summary>
public static class SpawnSites
{
    /// <summary>The game's minimum distance between a spawn point and the player's unit (<c>SectorSpawnPoint._minPlayerDistance</c>).</summary>
    public const float MinPlayerDistance = 175f;

    /// <summary>
    ///     The distance from the player's unit an assaulting group keeps where it enters over the sectors at a defence: beyond
    ///     the corners of a 16:9 screen (133 units at the widest zoom, with the pointer in the corner), but near enough that a
    ///     unit defending one side doesn't keep attackers off the ways in behind it.
    /// </summary>
    public const float MinAssaultPlayerDistance = 135f;

    /// <summary>The minimum distance between a spawn point, or a place its group holds, and a guarded place.</summary>
    public const float MinSiteDistance = 175f;

    /// <summary>The index of the site nearest <paramref name="anchor" />.</summary>
    public static int Nearest(IReadOnlyList<SpawnSite> sites, Vector2 player, Vector2 anchor, IReadOnlyCollection<Vector2>? guarded = null)
    {
        var away = Away(sites, player, guarded ?? []);
        return away.Count == 0 ? Farthest(sites, player) : away.OrderBy(i => Vector2.Distance(sites[i].Position, anchor)).First();
    }

    /// <summary>
    ///     The index of a site, picked with <paramref name="random" /> (a number from 0 below its argument), among those of
    ///     the groups with the least <paramref name="load" /> (groups spawned so far per site group; none when missing) that
    ///     lie <paramref name="playerDistance" /> from the player's unit.
    /// </summary>
    public static int Spread(IReadOnlyList<SpawnSite> sites, Vector2 player, IReadOnlyDictionary<int, int> load, Func<int, int> random,
        IReadOnlyCollection<Vector2>? guarded = null, float playerDistance = MinPlayerDistance)
    {
        var away = Away(sites, player, guarded ?? [], playerDistance);
        if (away.Count == 0)
            return Farthest(sites, player);

        int Load(int site) => load.TryGetValue(sites[site].Group, out var n) ? n : 0;
        var least = away.Min(Load);
        var candidates = away.Where(i => Load(i) == least).ToList();
        return candidates[random(candidates.Count)];
    }

    // The sites away from the player's unit that keep clear of the guarded places with their holds, else with their
    // positions, else the one of them farthest from the guarded places.
    private static List<int> Away(IReadOnlyList<SpawnSite> sites, Vector2 player, IReadOnlyCollection<Vector2> guarded,
        float playerDistance = MinPlayerDistance)
    {
        var away = Enumerable.Range(0, sites.Count).Where(i => Vector2.Distance(sites[i].Position, player) >= playerDistance).ToList();
        if (guarded.Count == 0 || away.Count == 0)
            return away;

        bool Clear(Vector2 at) => guarded.All(g => Vector2.Distance(at, g) >= MinSiteDistance);
        var holding = away.Where(i => Clear(sites[i].Position) && (sites[i].Holds ?? []).All(Clear)).ToList();
        if (holding.Count > 0)
            return holding;
        var clear = away.Where(i => Clear(sites[i].Position)).ToList();
        if (clear.Count > 0)
            return clear;
        return [away.OrderByDescending(i => guarded.Min(g => Vector2.Distance(sites[i].Position, g))).First()];
    }

    private static int Farthest(IReadOnlyList<SpawnSite> sites, Vector2 player) =>
        Enumerable.Range(0, sites.Count).OrderByDescending(i => Vector2.Distance(sites[i].Position, player)).First();
}
