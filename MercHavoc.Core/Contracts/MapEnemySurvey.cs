using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>A living enemy unit in a mission scene.</summary>
/// <param name="Id">The unit's root object.</param>
/// <param name="Group">The object of the unit group it belongs to, if any.</param>
/// <param name="Path">The unit's root object and its ancestors, from the unit up.</param>
public sealed record MapUnit(int Id, int? Group, IReadOnlyList<int> Path);

/// <summary>
///     The living enemy units of a contract's mission by origin: spawned (by the map's sectors and waves or the
///     contract's force: a spawned object is the unit or one of its ancestors), objective targets of the contract's own
///     objectives (a target object is the unit, one of its ancestors or one of its descendants), or else pre-placed on
///     the map.
/// </summary>
/// <param name="Preplaced">The pre-placed units.</param>
/// <param name="Spawned">The spawned units.</param>
/// <param name="Targets">The objective target units that aren't spawned.</param>
/// <param name="RemovalRoots">
///     The objects that take the pre-placed units off the map: a unit group whose units are all pre-placed and that
///     holds no target object, else each pre-placed unit.
/// </param>
public sealed record MapEnemySurvey(IReadOnlyList<MapUnit> Preplaced, IReadOnlyList<MapUnit> Spawned, IReadOnlyList<MapUnit> Targets, IReadOnlyList<int> RemovalRoots)
{
    /// <summary>
    ///     The survey of <paramref name="units" />, given the spawned objects and the paths (object and ancestors, from the
    ///     object up) of the contract's objective target objects.
    /// </summary>
    public static MapEnemySurvey Of(IReadOnlyCollection<MapUnit> units, IReadOnlyCollection<int> spawned, IReadOnlyCollection<IReadOnlyList<int>> targets)
    {
        bool Spawned(MapUnit unit) => unit.Path.Any(spawned.Contains);
        bool Target(MapUnit unit) => targets.Any(t => unit.Path.Contains(t[0]) || t.Contains(unit.Id));

        var notSpawned = units.Where(u => !Spawned(u)).ToList();
        var preplaced = notSpawned.Where(u => !Target(u)).ToList();

        var wholeGroups = preplaced.Where(u => u.Group != null).Select(u => u.Group!.Value).Distinct()
            .Where(g => notSpawned.Where(u => u.Group == g).All(preplaced.Contains) && !targets.Any(t => t.Contains(g)))
            .ToHashSet();
        var roots = preplaced.Where(u => u.Group is not { } group || !wholeGroups.Contains(group)).Select(u => u.Id)
            .Concat(wholeGroups).ToList();

        return new MapEnemySurvey(preplaced, units.Where(Spawned).ToList(), notSpawned.Where(Target).ToList(), roots);
    }
}
