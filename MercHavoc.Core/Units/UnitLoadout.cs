using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Units;

/// <summary>A weapon on a weapon mount.</summary>
/// <param name="Mount">Index of the chassis's weapon mount.</param>
/// <param name="Item">Identifier of the weapon.</param>
public sealed record WeaponFit(int Mount, string Item);

/// <summary>A module in a module mount.</summary>
/// <param name="Mount">Index of the chassis's module mount.</param>
/// <param name="Slot">The mount slot the module is anchored at.</param>
/// <param name="Item">Identifier of the module.</param>
public sealed record ModuleFit(int Mount, int Slot, string Item);

/// <summary>A support item (artillery, drones, turrets) in one of the support slots.</summary>
/// <param name="Slot">Index of the support slot.</param>
/// <param name="Item">Identifier of the support item.</param>
public sealed record SupportFit(int Slot, string Item);

/// <summary>Weapons that fire together.</summary>
/// <param name="Salvo">True if the group fires in a salvo.</param>
/// <param name="Mounts">The weapon mounts in the group.</param>
public sealed record WeaponGroup(bool Salvo, IReadOnlyList<int> Mounts);

/// <summary>What a unit has fitted: weapons, modules and support items, and how its weapons are grouped.</summary>
/// <param name="Weapons">Fitted weapons by mount.</param>
/// <param name="Modules">Fitted modules by mount and slot.</param>
/// <param name="Supports">Fitted support items by slot.</param>
/// <param name="WeaponGroups">The weapon groups; empty means the game's default grouping for the chassis.</param>
public sealed record UnitLoadout(
    IReadOnlyList<WeaponFit> Weapons,
    IReadOnlyList<ModuleFit> Modules,
    IReadOnlyList<SupportFit> Supports,
    IReadOnlyList<WeaponGroup> WeaponGroups)
{
    /// <summary>A loadout with nothing fitted.</summary>
    public static UnitLoadout Empty { get; } = new([], [], [], []);

    /// <summary>The identifier of every fitted item, once per item fitted.</summary>
    public IEnumerable<string> Items =>
        Weapons.Select(weapon => weapon.Item)
            .Concat(Modules.Select(module => module.Item))
            .Concat(Supports.Select(support => support.Item));

    /// <summary>True if <paramref name="other" /> fits the same items on the same mounts and slots, with the same weapon groups.</summary>
    public bool SameAs(UnitLoadout other) =>
        Weapons.SequenceEqual(other.Weapons) && Modules.SequenceEqual(other.Modules) && Supports.SequenceEqual(other.Supports) &&
        WeaponGroups.Count == other.WeaponGroups.Count &&
        WeaponGroups.Zip(other.WeaponGroups, (group, otherGroup) => group.Salvo == otherGroup.Salvo && group.Mounts.SequenceEqual(otherGroup.Mounts))
            .All(same => same);

    /// <summary>How many of <paramref name="item" /> are fitted.</summary>
    public int Count(string item) => Items.Count(fitted => string.Equals(fitted, item, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     This loadout with one <paramref name="item" /> taken off: with a <paramref name="mount" />, the weapon on that
    ///     mount if it holds the item; without one, its first weapon, module or support fit, in that order. A removed
    ///     weapon's mount leaves its weapon groups. Fits in <paramref name="keep" /> are never taken off. Unchanged if the
    ///     item isn't fitted there.
    /// </summary>
    public UnitLoadout Without(string item, int? mount = null, UnitLoadout? keep = null)
    {
        keep ??= Empty;
        bool Is(string fitted) => string.Equals(fitted, item, StringComparison.OrdinalIgnoreCase);

        if (Weapons.FirstOrDefault(w => (mount == null || w.Mount == mount) && Is(w.Item) && !keep.Weapons.Contains(w)) is { } weapon)
            return this with
            {
                Weapons = Weapons.Where(w => w != weapon).ToList(),
                WeaponGroups = WeaponGroups.Select(g => g with { Mounts = g.Mounts.Where(m => m != weapon.Mount).ToList() })
                    .Where(g => g.Mounts.Count > 0).ToList()
            };
        if (Modules.FirstOrDefault(m => Is(m.Item) && !keep.Modules.Contains(m)) is { } module)
            return this with { Modules = Modules.Where(m => m != module).ToList() };
        if (Supports.FirstOrDefault(s => Is(s.Item) && !keep.Supports.Contains(s)) is { } support)
            return this with { Supports = Supports.Where(s => s != support).ToList() };
        return this;
    }
}
