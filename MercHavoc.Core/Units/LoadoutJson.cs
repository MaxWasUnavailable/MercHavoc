using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Units;

/// <summary>
///     The JSON shape of a loadout in content files: <c>weapons</c> (<c>mount</c>, <c>item</c>), <c>modules</c>
///     (<c>mount</c>, <c>slot</c>, <c>item</c>) and <c>supports</c> (<c>slot</c>, <c>item</c>), each entry optionally
///     <c>locked</c> where the file allows it. Field names match case-insensitively and an omitted list is empty.
/// </summary>
internal static class LoadoutJson
{
    /// <summary>The number of weapon mounts a loadout can address.</summary>
    public const int MaxWeaponMounts = 16;

    /// <summary>True if any of the lists has an entry.</summary>
    public static bool Any(List<WeaponDto?>? weapons, List<ModuleDto?>? modules, List<SupportDto?>? supports) =>
        weapons is { Count: > 0 } || modules is { Count: > 0 } || supports is { Count: > 0 };

    /// <summary>
    ///     The loadout the lists describe, and the part of it that is locked; malformed entries are reported in
    ///     <paramref name="errors" />, starting with <paramref name="where" />. Locked entries are an error unless
    ///     <paramref name="lockable" />.
    /// </summary>
    public static (UnitLoadout Loadout, UnitLoadout Locked) ToLoadout(List<WeaponDto?>? weaponDtos, List<ModuleDto?>? moduleDtos,
        List<SupportDto?>? supportDtos, string where, List<string> errors, bool lockable = false)
    {
        var weapons = (weaponDtos ?? []).Select(w => w ?? new WeaponDto()).ToList();
        foreach (var weapon in weapons)
            if (weapon.Mount is < 0 or >= MaxWeaponMounts || string.IsNullOrWhiteSpace(weapon.Item))
                errors.Add($"{where}: each weapon needs an item and a mount from 0 to {MaxWeaponMounts - 1}");
        foreach (var mount in weapons.GroupBy(w => w.Mount).Where(g => g.Count() > 1))
            errors.Add($"{where}: weapon mount {mount.Key} is used more than once");

        var modules = (moduleDtos ?? []).Select(m => m ?? new ModuleDto()).ToList();
        foreach (var module in modules)
            if (module.Mount < 0 || module.Slot < 0 || string.IsNullOrWhiteSpace(module.Item))
                errors.Add($"{where}: each module needs an item, a mount and a slot");

        var supports = (supportDtos ?? []).Select(s => s ?? new SupportDto()).ToList();
        foreach (var support in supports)
            if (support.Slot < 0 || string.IsNullOrWhiteSpace(support.Item))
                errors.Add($"{where}: each support item needs an item and a slot");
        foreach (var slot in supports.GroupBy(s => s.Slot).Where(g => g.Count() > 1))
            errors.Add($"{where}: support slot {slot.Key} is used more than once");

        if (!lockable && (weapons.Any(w => w.Locked) || modules.Any(m => m.Locked) || supports.Any(s => s.Locked)))
            errors.Add($"{where}: only variants can lock items");

        UnitLoadout Loadout(bool lockedOnly) => new(
            weapons.Where(w => !lockedOnly || w.Locked).Select(w => new WeaponFit(w.Mount, w.Item ?? "")).ToList(),
            modules.Where(m => !lockedOnly || m.Locked).Select(m => new ModuleFit(m.Mount, m.Slot, m.Item ?? "")).ToList(),
            supports.Where(s => !lockedOnly || s.Locked).Select(s => new SupportFit(s.Slot, s.Item ?? "")).ToList(),
            []);
        return (Loadout(false), Loadout(true));
    }

    internal sealed class WeaponDto
    {
        public int Mount { get; set; } = -1;
        public string? Item { get; set; }
        public bool Locked { get; set; }
    }

    internal sealed class ModuleDto
    {
        public int Mount { get; set; } = -1;
        public int Slot { get; set; } = -1;
        public string? Item { get; set; }
        public bool Locked { get; set; }
    }

    internal sealed class SupportDto
    {
        public int Slot { get; set; } = -1;
        public string? Item { get; set; }
        public bool Locked { get; set; }
    }
}
