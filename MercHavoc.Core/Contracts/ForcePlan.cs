using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>How a contract's force is fielded in its mission.</summary>
public enum ForceMode
{
    /// <summary>The force replaces the map's own spawning.</summary>
    Fielded,

    /// <summary>The force is fielded and the map's own spawning keeps running alongside it.</summary>
    Ambient,

    /// <summary>The force isn't fielded; the map's own spawning runs as without a force.</summary>
    MapSpawning
}

/// <summary>How a contract's force is fielded in its mission, decided once the mission's scene is loaded.</summary>
/// <param name="Mode">How it is fielded.</param>
/// <param name="Reason">Why it is fielded other than the force asks, or null when it is fielded as it asks.</param>
public sealed record ForcePlan(ForceMode Mode, string? Reason = null)
{
    /// <summary>True when the map's own spawning is switched off.</summary>
    public bool ReplacesMapSpawning => Mode == ForceMode.Fielded;

    /// <summary>
    ///     The plan for <paramref name="force" /> in a mission whose scene has <paramref name="loadedGroups" /> (the unit
    ///     group asset names it can spawn), with <paramref name="groupScore" /> giving a group's elimination score and
    ///     <paramref name="quota" /> the highest elimination quota among the contract's objectives (0 for none). A force with
    ///     a group the scene lacks isn't fielded. A force that isn't ambient but can't score the quota is fielded as ambient,
    ///     so the objective stays reachable.
    /// </summary>
    public static ForcePlan For(ContractForce force, IReadOnlyCollection<string> loadedGroups, Func<string, int> groupScore, int quota)
    {
        var missing = force.GroupNames.Where(g => !loadedGroups.Contains(g)).ToList();
        if (missing.Count > 0)
            return new ForcePlan(ForceMode.MapSpawning, $"unit group(s) {string.Join(", ", missing)} not loaded on this map");
        if (force.Ambient)
            return new ForcePlan(ForceMode.Ambient);
        if (force.MaxScore(groupScore) is { } score && score < quota)
            return new ForcePlan(ForceMode.Ambient, $"elimination quota {quota} is above the force's score {score}");
        return new ForcePlan(ForceMode.Fielded);
    }
}
