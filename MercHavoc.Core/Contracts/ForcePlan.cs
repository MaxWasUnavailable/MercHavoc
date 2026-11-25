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
    MapSpawning,

    /// <summary>
    ///     The force of variants can't be fielded, and the map's own spawning, which fields another faction, stays off: no
    ///     enemy is fielded and the objectives counting the force never complete.
    /// </summary>
    Unfielded
}

/// <summary>How a contract's force is fielded in its mission, decided once the mission's scene is loaded.</summary>
/// <param name="Mode">How it is fielded.</param>
/// <param name="Reason">Why it is fielded other than the force asks, or null when it is fielded as it asks.</param>
public sealed record ForcePlan(ForceMode Mode, string? Reason = null)
{
    /// <summary>True when the map's own spawning is switched off.</summary>
    public bool ReplacesMapSpawning => Mode is ForceMode.Fielded or ForceMode.Unfielded;

    /// <summary>True when the force is fielded.</summary>
    public bool FieldsForce => Mode is ForceMode.Fielded or ForceMode.Ambient;

    /// <summary>
    ///     The plan for <paramref name="force" /> in a mission whose scene has <paramref name="loadedGroups" /> (the unit
    ///     group asset names it can spawn) and that can spawn <paramref name="variants" /> (ids; none when omitted). A
    ///     force with a group the scene lacks, or a variant it can't spawn, isn't fielded: it falls back to the map's own
    ///     spawning, unless it has variants (a human faction's), which the map never fields in its place. An imported unit
    ///     (<see cref="ContractForce.Imports" />) that isn't loaded costs only the spawns that list it.
    /// </summary>
    public static ForcePlan For(ContractForce force, IReadOnlyCollection<string> loadedGroups, IReadOnlyCollection<string>? variants = null)
    {
        var fallback = force.Variants.Count > 0 ? ForceMode.Unfielded : ForceMode.MapSpawning;
        var missing = force.GroupNames.Where(g => !loadedGroups.Contains(g)).ToList();
        if (missing.Count > 0)
            return new ForcePlan(fallback, $"unit group(s) {string.Join(", ", missing)} not loaded on this map");
        var unavailable = force.Variants.Where(v => variants == null || !variants.Contains(v)).ToList();
        if (unavailable.Count > 0)
            return new ForcePlan(fallback, $"variant(s) {string.Join(", ", unavailable)} can't be spawned");
        return new ForcePlan(force.Ambient ? ForceMode.Ambient : ForceMode.Fielded);
    }
}
