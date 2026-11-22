using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Units;

/// <summary>A weapon mount that takes other items than the chassis's, or none when it is removed.</summary>
/// <param name="Mount">Index of the chassis's weapon mount.</param>
/// <param name="Spec">What the mount takes instead.</param>
public sealed record WeaponMountOverride(int Mount, EquipmentMountSpec Spec);

/// <summary>A module mount of another type or slot count than the chassis's.</summary>
/// <param name="Mount">Index of the chassis's module mount.</param>
/// <param name="Spec">The mount instead.</param>
public sealed record ModuleMountOverride(int Mount, ModuleMountSpec Spec);

/// <summary>
///     How a unit's chassis differs from the stock chassis: mounts that take other items or are removed, items locked on its
///     mounts, and traits. A removed weapon mount takes nothing, so the unit fields no weapon there. A locked item is a permanent part of the unit: no refit removes, replaces or moves it, it is sold with the
///     unit, and it never risks loss with a destroyed section, which repairs restore it with. A unit built as a variant
///     keeps a copy of its variant's changes, its traits' effects included, so later content changes don't alter it.
/// </summary>
/// <param name="WeaponMounts">The weapon mounts that differ, at most one per mount.</param>
/// <param name="ModuleMounts">The module mounts that differ, at most one per mount.</param>
/// <param name="Locked">The locked items with their mounts and slots; they are also in the unit's loadout.</param>
/// <param name="Traits">The unit's traits; null for none.</param>
public sealed record ChassisChanges(
    IReadOnlyList<WeaponMountOverride> WeaponMounts,
    IReadOnlyList<ModuleMountOverride> ModuleMounts,
    UnitLoadout Locked,
    IReadOnlyList<Trait>? Traits = null)
{
    /// <summary>A stock chassis.</summary>
    public static ChassisChanges None { get; } = new([], [], UnitLoadout.Empty);

    /// <summary>The unit's traits.</summary>
    public IReadOnlyList<Trait> Traits { get; init; } = Traits ?? [];

    /// <summary>True if any mount differs from the chassis's.</summary>
    public bool ChangesMounts => WeaponMounts.Count > 0 || ModuleMounts.Count > 0;

    /// <summary>
    ///     True if the unit's vehicle data differs from the chassis's: a mount differs, or a trait changes a chassis stat
    ///     or adds a vehicle or mount modifier.
    /// </summary>
    public bool ChangesVehicleData => ChangesMounts || Traits.Any(trait => trait.Effects.Any(effect => effect.ChangesVehicleData));

    /// <summary>True for a stock chassis: no mount differs, nothing is locked and there are no traits.</summary>
    public bool IsNone => !ChangesMounts && !Locked.Items.Any() && Traits.Count == 0;

    /// <summary><paramref name="mounts" /> with the overridden mounts replaced; overrides of mounts it doesn't have are left out.</summary>
    public ChassisMounts Apply(ChassisMounts mounts) => mounts with
    {
        Weapons = mounts.Weapons.Select((mount, index) => WeaponMounts.FirstOrDefault(o => o.Mount == index)?.Spec ?? mount).ToList(),
        Modules = mounts.Modules.Select((mount, index) => ModuleMounts.FirstOrDefault(o => o.Mount == index)?.Spec ?? mount).ToList()
    };

    /// <summary>True if the weapon mount <paramref name="mount" /> is removed.</summary>
    public bool RemovesWeaponMount(int mount) => WeaponMounts.Any(o => o.Mount == mount && o.Spec.IsRemoved);

    /// <summary>True if <paramref name="loadout" /> fits a weapon on a removed weapon mount.</summary>
    public bool FillsRemovedMount(UnitLoadout loadout) => loadout.Weapons.Any(weapon => RemovesWeaponMount(weapon.Mount));

    /// <summary>True if a weapon is locked on the weapon mount <paramref name="mount" />.</summary>
    public bool LocksWeaponMount(int mount) => Locked.Weapons.Any(weapon => weapon.Mount == mount);

    /// <summary>True if a module is locked at <paramref name="anchor" /> of the module mount <paramref name="mount" />.</summary>
    public bool LocksModule(int mount, int anchor) => Locked.Modules.Any(module => module.Mount == mount && module.Slot == anchor);

    /// <summary>
    ///     True if <paramref name="item" /> on the weapon mount <paramref name="mount" /> is a locked weapon; with an
    ///     unknown mount, if the item is locked on any weapon mount.
    /// </summary>
    public bool LocksWeapon(string item, int? mount) =>
        Locked.Weapons.Any(weapon => (mount == null || weapon.Mount == mount) && string.Equals(weapon.Item, item, StringComparison.OrdinalIgnoreCase));

    /// <summary>True if <paramref name="loadout" /> holds every locked item on its own mount or slot.</summary>
    public bool Keeps(UnitLoadout loadout) =>
        Locked.Weapons.All(loadout.Weapons.Contains) && Locked.Modules.All(loadout.Modules.Contains);

    /// <summary>The items of <paramref name="loadout" /> that aren't locked, once per item fitted.</summary>
    public IEnumerable<string> Unlocked(UnitLoadout loadout) =>
        loadout.Weapons.Where(weapon => !Locked.Weapons.Contains(weapon)).Select(weapon => weapon.Item)
            .Concat(loadout.Modules.Where(module => !Locked.Modules.Contains(module)).Select(module => module.Item));
}
