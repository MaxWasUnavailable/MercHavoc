using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     Splits squads of a force's start into pickets that guard places: the squads' own units, dealt out in smaller guards.
/// </summary>
public static class Pickets
{
    /// <summary>
    ///     How many of the <paramref name="places" /> without a guard each squad takes, given the unit groups each has
    ///     (<paramref name="groups" />): each place goes to the first squad with none yet, else to the one with the most
    ///     groups to a place, until the places or the groups run out.
    /// </summary>
    public static IReadOnlyList<int> Share(IReadOnlyList<int> groups, int places)
    {
        var taken = new int[groups.Count];
        for (var place = 0; place < places; place++)
        {
            var able = Enumerable.Range(0, groups.Count).Where(i => taken[i] < groups[i]).ToList();
            if (able.Count == 0)
                break;
            taken[able.OrderByDescending(i => taken[i] == 0 ? double.MaxValue : (double)groups[i] / taken[i]).First()]++;
        }

        return taken;
    }

    /// <summary>
    ///     How many of the <paramref name="places" /> without a guard each guarding and each patrolling squad takes, given the
    ///     unit groups each has: one for each guard, then the patrols' share, then further ones for the guards. A patrol
    ///     that takes none stays one.
    /// </summary>
    public static (IReadOnlyList<int> Guards, IReadOnlyList<int> Patrols) Share(IReadOnlyList<int> guards, IReadOnlyList<int> patrols, int places)
    {
        var left = Math.Max(0, places - guards.Count);
        var taken = Share(patrols, left);
        return (Share(guards, guards.Count + left - taken.Sum()), taken);
    }

    /// <summary>
    ///     One copy of <paramref name="spawn" /> as <paramref name="parts" /> spawns that guard the objectives, its groups
    ///     dealt out over them in turn.
    /// </summary>
    public static IReadOnlyList<ForceSpawn> Split(ForceSpawn spawn, int parts) =>
        Enumerable.Range(0, parts).Select(part => spawn with
        {
            Groups = Dealt(spawn.Groups, part, parts),
            GroupTags = spawn.GroupTags is { } tags ? Dealt(tags, part, parts) : null,
            Count = 1,
            At = new ForcePlacement(ForcePlacementKind.Objectives),
            Order = ForceOrder.Guard
        }).ToList();

    private static IReadOnlyList<T> Dealt<T>(IReadOnlyList<T> items, int part, int parts) => items.Where((_, i) => i % parts == part).ToList();
}
