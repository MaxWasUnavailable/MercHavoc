using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>A place a force's group can spawn at.</summary>
/// <param name="Group">The sector or area it belongs to, for spreading groups over them.</param>
/// <param name="Position">Its map position.</param>
public readonly record struct SpawnSite(int Group, Vector2 Position);

/// <summary>
///     Picking where a force's group spawns. Sites within <see cref="MinPlayerDistance" /> of the player's unit are used
///     only when no other is left, and then the one farthest from it.
/// </summary>
public static class SpawnSites
{
    /// <summary>The game's minimum distance between a spawn point and the player's unit (<c>SectorSpawnPoint._minPlayerDistance</c>).</summary>
    public const float MinPlayerDistance = 175f;

    /// <summary>The index of the site nearest <paramref name="anchor" />.</summary>
    public static int Nearest(IReadOnlyList<SpawnSite> sites, Vector2 player, Vector2 anchor)
    {
        var away = Away(sites, player);
        return away.Count == 0 ? Farthest(sites, player) : away.OrderBy(i => Vector2.Distance(sites[i].Position, anchor)).First();
    }

    /// <summary>
    ///     The index of a site, picked with <paramref name="random" /> (a number from 0 below its argument), among those of
    ///     the groups with the least <paramref name="load" /> (groups spawned so far per site group; none when missing).
    /// </summary>
    public static int Spread(IReadOnlyList<SpawnSite> sites, Vector2 player, IReadOnlyDictionary<int, int> load, Func<int, int> random)
    {
        var away = Away(sites, player);
        if (away.Count == 0)
            return Farthest(sites, player);

        int Load(int site) => load.TryGetValue(sites[site].Group, out var n) ? n : 0;
        var least = away.Min(Load);
        var candidates = away.Where(i => Load(i) == least).ToList();
        return candidates[random(candidates.Count)];
    }

    private static List<int> Away(IReadOnlyList<SpawnSite> sites, Vector2 player) =>
        Enumerable.Range(0, sites.Count).Where(i => Vector2.Distance(sites[i].Position, player) >= MinPlayerDistance).ToList();

    private static int Farthest(IReadOnlyList<SpawnSite> sites, Vector2 player) =>
        Enumerable.Range(0, sites.Count).OrderByDescending(i => Vector2.Distance(sites[i].Position, player)).First();
}
