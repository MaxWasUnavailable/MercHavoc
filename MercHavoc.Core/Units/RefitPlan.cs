using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Units;

/// <summary>The kind of a chassis mount.</summary>
public enum MountKind
{
    /// <summary>A weapon mount, holding one weapon.</summary>
    Weapon,

    /// <summary>A module mount, holding modules in its slots.</summary>
    Module
}

/// <summary>What a refit fits on and removes from one mount.</summary>
/// <param name="Kind">The kind of mount.</param>
/// <param name="Mount">Index of the chassis's mount of that kind.</param>
/// <param name="Number">The mount's number for the player, from 1, counting only the unit's weapon mounts that aren't removed.</param>
/// <param name="Fitted">Items the refit puts on the mount.</param>
/// <param name="Removed">Items the refit takes off the mount.</param>
public sealed record MountChange(MountKind Kind, int Mount, int Number, IReadOnlyList<GearStock> Fitted, IReadOnlyList<GearStock> Removed);

/// <summary>
///     A refit before it is confirmed: what it changes on each mount, whether it regroups the weapons, and what it would
///     cost and take at the refit rates. A module moved to another slot of its mount shows as removed and fitted there; a
///     weapon moved to another mount on both mounts. Moves are free (<see cref="Change" /> counts items, not mounts).
/// </summary>
/// <param name="Mounts">The changed mounts, weapon mounts first, each kind by index.</param>
/// <param name="WeaponGroupsChanged">
///     True if the weapon groups differ: without the mounts the unit's chassis changes remove, and with no groups
///     standing for the game's default grouping.
/// </param>
/// <param name="Change">The items fitted and removed overall.</param>
/// <param name="Cost">Scrip the refit costs.</param>
/// <param name="Days">Days the refit puts the unit in work.</param>
public sealed record RefitPlan(IReadOnlyList<MountChange> Mounts, bool WeaponGroupsChanged, LoadoutChange Change, int Cost, int Days)
{
    /// <summary>True if the refit changes no mount and no weapon group.</summary>
    public bool IsEmpty => Mounts.Count == 0 && !WeaponGroupsChanged;

    /// <summary>
    ///     The refit of <paramref name="unit" /> from its loadout to <paramref name="loadout" /> at <paramref name="rates" />;
    ///     a loadout without weapon groups has <paramref name="defaultGroups" />, the game's default grouping for the chassis.
    /// </summary>
    public static RefitPlan For(UnitInstance unit, UnitLoadout loadout, RefitRates rates, IReadOnlyList<WeaponGroup>? defaultGroups = null)
    {
        var from = unit.Loadout;
        var weapons = from.Weapons.Concat(loadout.Weapons).Select(w => w.Mount).Distinct().OrderBy(m => m)
            .Select(mount => Mount(MountKind.Weapon, mount, WeaponNumber(unit.Changes, mount),
                from.Weapons.Where(w => w.Mount == mount && !loadout.Weapons.Contains(w)).Select(w => w.Item),
                loadout.Weapons.Where(w => w.Mount == mount && !from.Weapons.Contains(w)).Select(w => w.Item)));
        var modules = from.Modules.Concat(loadout.Modules).Select(m => m.Mount).Distinct().OrderBy(m => m)
            .Select(mount => Mount(MountKind.Module, mount, mount + 1,
                from.Modules.Where(m => m.Mount == mount && !loadout.Modules.Contains(m)).Select(m => m.Item),
                loadout.Modules.Where(m => m.Mount == mount && !from.Modules.Contains(m)).Select(m => m.Item)));
        var change = LoadoutChange.Between(from, loadout);
        return new RefitPlan(
            weapons.Concat(modules).Where(m => m.Fitted.Count > 0 || m.Removed.Count > 0).ToList(),
            !Grouped(from, unit.Changes, defaultGroups).SameGroupsAs(Grouped(loadout, unit.Changes, defaultGroups)),
            change,
            rates.CostOf(change),
            rates.DaysFor(change));
    }

    // The loadout with its weapon groups as the unit fields them: the defaults if it has none, without removed mounts.
    private static UnitLoadout Grouped(UnitLoadout loadout, ChassisChanges changes, IReadOnlyList<WeaponGroup>? defaults) => loadout with
    {
        WeaponGroups = (loadout.WeaponGroups.Count > 0 ? loadout.WeaponGroups : defaults ?? [])
            .Select(g => g with { Mounts = g.Mounts.Where(m => !changes.RemovesWeaponMount(m)).ToList() })
            .ToList()
    };

    private static MountChange Mount(MountKind kind, int mount, int number, IEnumerable<string> removed, IEnumerable<string> fitted) =>
        new(kind, mount, number, Counted(fitted), Counted(removed));

    private static List<GearStock> Counted(IEnumerable<string> items) =>
        items.GroupBy(item => item, StringComparer.OrdinalIgnoreCase).Select(g => new GearStock(g.Key, g.Count())).ToList();

    private static int WeaponNumber(ChassisChanges changes, int mount) =>
        Enumerable.Range(0, mount + 1).Count(m => !changes.RemovesWeaponMount(m));
}
