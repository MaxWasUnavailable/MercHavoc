using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Squads;

/// <summary>How the squad selection orders the roster.</summary>
public enum RosterSort
{
    /// <summary>By unit number.</summary>
    Number,

    /// <summary>By name, then number.</summary>
    Name,

    /// <summary>Best condition first, then by number.</summary>
    Condition,

    /// <summary>Highest threat first, then by number; units without a threat last.</summary>
    Threat
}

/// <summary>Orders units for the squad selection's roster.</summary>
public static class RosterOrder
{
    /// <summary><paramref name="units" /> ordered by <paramref name="sort" />, with <paramref name="threat" /> giving a unit's threat (null for none).</summary>
    public static IReadOnlyList<UnitInstance> Sort(IEnumerable<UnitInstance> units, RosterSort sort, Func<UnitInstance, int?> threat) => (sort switch
    {
        RosterSort.Name => units.OrderBy(u => u.Name, StringComparer.OrdinalIgnoreCase).ThenBy(u => u.Id),
        RosterSort.Condition => units.OrderByDescending(u => u.Condition).ThenBy(u => u.Id),
        RosterSort.Threat => units.OrderByDescending(u => threat(u) ?? int.MinValue).ThenBy(u => u.Id),
        _ => units.OrderBy(u => u.Id)
    }).ToList();
}
