using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>A living enemy unit in a mission scene.</summary>
/// <param name="Id">The unit's root object.</param>
/// <param name="Group">The object of the unit group it belongs to, if any.</param>
/// <param name="Path">The unit's root object and its ancestors, from the unit up.</param>
/// <param name="InactiveSelf">The objects on its path that are inactive themselves; none for an active unit.</param>
public sealed record MapUnit(int Id, int? Group, IReadOnlyList<int> Path, IReadOnlyList<int>? InactiveSelf = null)
{
    /// <summary>Whether the unit is active in the scene.</summary>
    public bool Active => InactiveSelf is not { Count: > 0 };
}

/// <summary>The objects of a contract's mission scene that decide what happens to its enemy units.</summary>
/// <param name="Targets">
///     The paths (object and ancestors, from the object up) of the target objects of the contract's own objectives.
/// </param>
/// <param name="MissionObjects">The contract mission's objects, which its handler activates once the mission starts.</param>
/// <param name="OtherMissionObjects">The objects of the map's other missions, which their handlers put away.</param>
/// <param name="ObjectiveTargets">
///     The objects carrying an objective target of any objective, which an objective that isn't active keeps activating.
/// </param>
/// <param name="UnselectedTargets">The target objects of the contract's objectives that weren't selected.</param>
public sealed record MapObjects(
    IReadOnlyCollection<IReadOnlyList<int>> Targets,
    IReadOnlyCollection<int> MissionObjects,
    IReadOnlyCollection<int> OtherMissionObjects,
    IReadOnlyCollection<int> ObjectiveTargets,
    IReadOnlyCollection<int> UnselectedTargets);

/// <summary>
///     The enemy units a contract's mission scene holds before anything spawns, by what happens to them. The units
///     considered are the active ones and the inactive ones that the contract mission activates as it starts: every
///     object on their path that is inactive itself is one of its objects. Units inactive in their own right wait for a
///     scene event and stay. The objective targets of the contract's own objectives stay (a target object is the unit, one of its
///     ancestors or one of its descendants). Units in the objects of the map's other missions are left to those
///     missions, and units carrying an objective target can't be put away. Every other unit was placed by the map and is
///     removed.
/// </summary>
/// <param name="Removed">The units the map placed, which are removed.</param>
/// <param name="Targets">The objective target units, active or not, which stay.</param>
/// <param name="SelectedTargets">The objective target units that aren't under a target its objective didn't select.</param>
/// <param name="Left">The units in other missions' objects or carrying an objective target, which are left as they are.</param>
/// <param name="RemovalRoots">
///     The objects that take the removed units off the map: a unit group whose units are all removed, that holds no
///     target object and carries no objective target, else each removed unit.
/// </param>
public sealed record MapClearance(
    IReadOnlyList<MapUnit> Removed,
    IReadOnlyList<MapUnit> Targets,
    IReadOnlyList<MapUnit> SelectedTargets,
    IReadOnlyList<MapUnit> Left,
    IReadOnlyList<int> RemovalRoots)
{
    /// <summary>The clearance of <paramref name="units" /> among the scene's <paramref name="objects" />.</summary>
    public static MapClearance Of(IReadOnlyCollection<MapUnit> units, MapObjects objects)
    {
        bool Considered(MapUnit unit) => unit.Active || unit.InactiveSelf!.All(objects.MissionObjects.Contains);
        bool Target(MapUnit unit) => objects.Targets.Any(t => unit.Path.Contains(t[0]) || t.Contains(unit.Id));
        bool Left(MapUnit unit) => unit.Path.Any(objects.OtherMissionObjects.Contains) || objects.ObjectiveTargets.Contains(unit.Id);

        var targets = units.Where(Target).ToList();
        var left = units.Where(u => Considered(u) && !Target(u) && Left(u)).ToList();
        var removed = units.Where(u => Considered(u) && !Target(u) && !Left(u)).ToList();

        var wholeGroups = removed.Where(u => u.Group != null).Select(u => u.Group!.Value).Distinct()
            .Where(g => units.Where(u => u.Group == g).All(removed.Contains) && !objects.Targets.Any(t => t.Contains(g)) &&
                        !objects.ObjectiveTargets.Contains(g))
            .ToHashSet();
        var roots = removed.Where(u => u.Group is not { } group || !wholeGroups.Contains(group)).Select(u => u.Id)
            .Concat(wholeGroups).ToList();

        var selected = targets.Where(u => !u.Path.Any(objects.UnselectedTargets.Contains)).ToList();
        return new MapClearance(removed, targets, selected, left, roots);
    }
}
