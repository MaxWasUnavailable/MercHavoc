using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Items;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Variants;

/// <summary>Where a variant appears.</summary>
public enum VariantAvailability
{
    /// <summary>The market sells it as a unit.</summary>
    Market,

    /// <summary>Starting scenarios may name it for their units.</summary>
    Scenarios
}

/// <summary>A weapon mount a variant changes or removes; what it leaves out stays as the chassis has it.</summary>
/// <param name="Mount">Index of the chassis's weapon mount.</param>
/// <param name="Sizes">The item sizes it takes instead, or null.</param>
/// <param name="Types">The item types it takes instead, or null.</param>
/// <param name="Modifiers">The modifiers it applies instead, or null.</param>
/// <param name="Removed">True if the variant removes the mount: it takes nothing (<see cref="EquipmentMountSpec.Removed" />).</param>
public sealed record WeaponMountChange(
    int Mount,
    IReadOnlyList<string>? Sizes,
    IReadOnlyList<string>? Types,
    IReadOnlyList<MountModifierSpec>? Modifiers,
    bool Removed = false);

/// <summary>A module mount a variant changes; what it leaves out stays as the chassis has it.</summary>
/// <param name="Mount">Index of the chassis's module mount.</param>
/// <param name="Type">The game's name of the mount type it is instead, or null.</param>
/// <param name="Slots">Its number of slots instead, or null.</param>
public sealed record ModuleMountChange(int Mount, string? Type, int? Slots);

/// <summary>The mounts a variant changes.</summary>
/// <param name="Weapons">The weapon mounts it changes.</param>
/// <param name="Modules">The module mounts it changes.</param>
public sealed record MountChanges(IReadOnlyList<WeaponMountChange> Weapons, IReadOnlyList<ModuleMountChange> Modules)
{
    /// <summary>No mount changed.</summary>
    public static MountChanges None { get; } = new([], []);
}

/// <summary>A named build of a chassis: the chassis with a loadout fitted, and where it appears.</summary>
/// <param name="Id">Stable identifier, recorded on units of the variant.</param>
/// <param name="Designation">The variant's designation, such as the chassis name and a pattern number.</param>
/// <param name="Nickname">An optional nickname shown after the designation.</param>
/// <param name="Chassis">Identifier of the chassis.</param>
/// <param name="Loadout">The items a unit of the variant comes with, the locked ones included.</param>
/// <param name="Availability">Where the variant appears.</param>
/// <param name="Price">A fixed market price that replaces the derived one; 0 keeps it off the market.</param>
/// <param name="Locked">The items of the loadout that are locked on their mounts; null for none.</param>
/// <param name="Mounts">The chassis mounts it changes; null for none.</param>
/// <param name="Traits">The ids of its unit traits, defined in the trait files; null for none.</param>
/// <param name="Requires">The modded items it needs (<see cref="ModRequirement" />); it is skipped while one isn't installed; null for none.</param>
public sealed record Variant(
    string Id,
    string Designation,
    string? Nickname,
    string Chassis,
    UnitLoadout Loadout,
    IReadOnlyCollection<VariantAvailability> Availability,
    int? Price = null,
    UnitLoadout? Locked = null,
    MountChanges? Mounts = null,
    IReadOnlyList<string>? Traits = null,
    IReadOnlyList<string>? Requires = null)
{
    /// <summary>The modded items it needs.</summary>
    public IReadOnlyList<string> Requires { get; init; } = Requires ?? [];

    /// <summary>The items of the loadout that are locked on their mounts.</summary>
    public UnitLoadout Locked { get; init; } = Locked ?? UnitLoadout.Empty;

    /// <summary>The chassis mounts it changes.</summary>
    public MountChanges Mounts { get; init; } = Mounts ?? MountChanges.None;

    /// <summary>The ids of its traits.</summary>
    public IReadOnlyList<string> Traits { get; init; } = Traits ?? [];

    /// <summary>
    ///     How a unit of the variant differs from the stock chassis, worked out against the chassis by
    ///     <see cref="Checked" />; none until then.
    /// </summary>
    public ChassisChanges Changes { get; init; } = ChassisChanges.None;

    /// <summary>The display name: the designation, with the nickname in quotes after it.</summary>
    public string Name => Nickname == null ? Designation : $"{Designation} \"{Nickname}\"";

    /// <summary>The short name: the nickname if it has one, else the designation.</summary>
    public string ShortName => Nickname ?? Designation;

    /// <summary>True if the variant appears in <paramref name="place" />.</summary>
    public bool AppearsIn(VariantAvailability place) => Availability.Contains(place);

    /// <summary>True for a plain build of its chassis: no traits, no locked items, no changed mounts and no item variants.</summary>
    public bool IsPlain =>
        Traits.Count == 0 && !Locked.Items.Any() && Mounts.Weapons.Count == 0 && Mounts.Modules.Count == 0 && !Loadout.Items.Any(ItemKey.IsKey);

    /// <summary>
    ///     True if the variant differs from <paramref name="stock" />, a plain build of its chassis: it has traits, locked
    ///     items, changed mounts or item variants, or its loadout fits other items (whatever their mounts and counts).
    /// </summary>
    public bool DiffersFrom(Variant stock) =>
        !IsPlain || !new HashSet<string>(Loadout.Items, StringComparer.OrdinalIgnoreCase).SetEquals(stock.Loadout.Items);

    /// <summary>
    ///     Checks the variant against <paramref name="content" /> and works out its <see cref="Changes" />. The chassis
    ///     must exist and be a chassis; each changed mount must be one the chassis has, with sizes, types, modifiers and
    ///     mount types the game knows; at least one weapon mount must remain; and the loadout must fit the changed mounts
    ///     (<see cref="LoadoutCheck" />), so a removed mount carries nothing. A locked weapon makes its mount take only
    ///     weapons of its size and type, so it may differ from what the chassis's mount takes; locked modules fit their
    ///     mounts like any other. Each trait must be a unit trait in <paramref name="traits" />, and a trait's mount
    ///     modifiers must name weapon mounts the chassis has. Returns the variant with its changes, its traits included, and
    ///     its identifiers spelt as the game spells them (they match case-insensitively), or null with the problems found.
    /// </summary>
    public Variant? Checked(ContentCatalog content, TraitBook traits, out IReadOnlyList<string> problems)
    {
        var where = $"Variant '{Id}'";
        var errors = new List<string>();
        problems = errors;
        if (!content.TryGet(Chassis, out var chassis))
            errors.Add($"{where}: unknown chassis '{Chassis}'");
        else if (chassis.Kind != ContentKind.Vehicle)
            errors.Add($"{where}: '{Chassis}' is not a chassis");
        if (errors.Count > 0)
            return null;

        var loadout = Canonical(Loadout, content);
        var lockedFits = Canonical(Locked, content);
        var stock = chassis.Mounts ?? ChassisMounts.None;
        var weapons = Mounts.Weapons
            .Select(change => WeaponMount(change, stock, content, where, errors))
            .Where(mount => mount != null)
            .Select(mount => mount!)
            .ToDictionary(mount => mount.Mount);
        foreach (var locked in lockedFits.Weapons)
            if (content.TryGet(locked.Item, out var item) && item.Kind == ContentKind.Equipment && locked.Mount >= 0 && locked.Mount < stock.Weapons.Count)
            {
                var mount = weapons.TryGetValue(locked.Mount, out var changed) ? changed.Spec : stock.Weapons[locked.Mount];
                if (!mount.IsRemoved)
                    weapons[locked.Mount] = new WeaponMountOverride(locked.Mount, mount with { Sizes = [item.Size], Types = [item.Type] });
            }

        if (stock.Weapons.Count > 0 && weapons.Values.Count(mount => mount.Spec.IsRemoved) >= stock.Weapons.Count)
            errors.Add($"{where}: every weapon mount is removed; at least one must remain");

        var modules = Mounts.Modules
            .Select(change => ModuleMount(change, stock, content, where, errors))
            .Where(mount => mount != null)
            .Select(mount => mount!)
            .ToList();
        var changes = new ChassisChanges(weapons.Values.OrderBy(mount => mount.Mount).ToList(), modules, lockedFits,
            Traits.Select(id => ResolveTrait(id, traits, stock, where, errors)).Where(trait => trait != null).Select(trait => trait!).ToList());
        errors.AddRange(LoadoutCheck.Problems(loadout, changes.Apply(stock), content, where));
        return errors.Count == 0 ? this with { Chassis = chassis.Guid, Loadout = loadout, Locked = lockedFits, Changes = changes } : null;
    }

    // The loadout with each item identifier spelt as the game spells it, so it matches what the game reads back.
    private static UnitLoadout Canonical(UnitLoadout loadout, ContentCatalog content)
    {
        string Guid(string item) => content.TryGet(item, out var known) ? known.Guid : item;
        return loadout with
        {
            Weapons = loadout.Weapons.Select(w => w with { Item = Guid(w.Item) }).ToList(),
            Modules = loadout.Modules.Select(m => m with { Item = Guid(m.Item) }).ToList()
        };
    }

    private static Trait? ResolveTrait(string id, TraitBook traits, ChassisMounts stock, string where, List<string> errors)
    {
        if (traits.Find(id, TraitTarget.Unit, "chassis variant", where, errors) is not { } trait)
            return null;

        var missing = TraitRules.Effects([trait], TraitEffectKind.MountModifier)
            .SelectMany(effect => effect.Mounts ?? [])
            .Where(mount => mount >= stock.Weapons.Count)
            .Distinct()
            .ToList();
        foreach (var mount in missing)
            errors.Add($"{where}: trait '{id}' changes weapon mount {mount}, which the chassis doesn't have; it has {stock.Weapons.Count}");
        return missing.Count == 0 ? trait : null;
    }

    private static WeaponMountOverride? WeaponMount(WeaponMountChange change, ChassisMounts stock, ContentCatalog content, string where, List<string> errors)
    {
        var count = errors.Count;
        if (change.Mount < 0 || change.Mount >= stock.Weapons.Count)
            errors.Add($"{where}: weapon mount {change.Mount} doesn't exist; the chassis has {stock.Weapons.Count}");
        foreach (var size in (change.Sizes ?? []).Where(size => !content.EquipmentSizes.Contains(size)))
            errors.Add($"{where}: weapon mount {change.Mount}: '{size}' isn't an item size");
        foreach (var type in (change.Types ?? []).Where(type => !content.EquipmentTypes.Contains(type)))
            errors.Add($"{where}: weapon mount {change.Mount}: '{type}' isn't an item type");
        foreach (var modifier in (change.Modifiers ?? []).Where(modifier => !content.MountModifierTypes.Contains(modifier.Type)))
            errors.Add($"{where}: weapon mount {change.Mount}: '{modifier.Type}' isn't a mount modifier");
        if (errors.Count > count)
            return null;

        if (change.Removed)
            return new WeaponMountOverride(change.Mount, EquipmentMountSpec.Removed);
        var mount = stock.Weapons[change.Mount];
        return new WeaponMountOverride(change.Mount, new EquipmentMountSpec(change.Sizes ?? mount.Sizes, change.Types ?? mount.Types, change.Modifiers ?? mount.Modifiers));
    }

    private static ModuleMountOverride? ModuleMount(ModuleMountChange change, ChassisMounts stock, ContentCatalog content, string where, List<string> errors)
    {
        if (change.Mount < 0 || change.Mount >= stock.Modules.Count)
        {
            errors.Add($"{where}: module mount {change.Mount} doesn't exist; the chassis has {stock.Modules.Count}");
            return null;
        }

        var mount = stock.Modules[change.Mount];
        if (change.Type == null)
            return new ModuleMountOverride(change.Mount, mount with { Slots = change.Slots ?? mount.Slots });
        if (content.TryGetModuleMountType(change.Type, out var types))
            return new ModuleMountOverride(change.Mount, new ModuleMountSpec(change.Slots ?? mount.Slots, types, change.Type));
        errors.Add($"{where}: module mount {change.Mount}: '{change.Type}' isn't a module mount type");
        return null;
    }
}
