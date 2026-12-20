using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Items;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Units;

/// <summary>
///     Checks a loadout against the mounts it is fitted to, the way the game's vehicle builder places items: a weapon
///     must be of a size and type its mount takes (a removed mount takes none), and a module of a type its mount takes,
///     within the mount's slots and clear of the other modules there, and fitted no more often than its uniqueness allows.
/// </summary>
public static class LoadoutCheck
{
    /// <summary>
    ///     The problems with fitting <paramref name="loadout" /> to <paramref name="mounts" />, with item facts from
    ///     <paramref name="content" />; each starts with <paramref name="where" />. Empty if it fits. Without
    ///     <paramref name="mounts" />, as for an unknown chassis, only the items themselves are checked.
    /// </summary>
    public static IReadOnlyList<string> Problems(UnitLoadout loadout, ChassisMounts? mounts, ContentCatalog content, string where)
    {
        var errors = new List<string>();
        foreach (var weapon in loadout.Weapons)
            if (Item(weapon.Item, ContentKind.Equipment, "weapon", content, where, errors) is { } item)
                CheckEquipment(item, weapon.Item, mounts?.Weapons, weapon.Mount, "weapon mount", where, errors);

        foreach (var mount in loadout.Modules.GroupBy(module => module.Mount))
            CheckModules(mount.Key, mount.ToList(), mounts, content, where, errors);
        CheckUniqueness(loadout.Modules, content, where, errors);
        return errors;
    }

    // The game's builder removes the other instances of a unique module as it places one, so content must not fit them.
    private static void CheckUniqueness(IReadOnlyList<ModuleFit> modules, ContentCatalog content, string where, List<string> errors)
    {
        foreach (var fits in modules.GroupBy(module => module.Item, StringComparer.OrdinalIgnoreCase))
        {
            if (!content.TryGet(fits.Key, out var item) || item.Kind != ContentKind.Module)
                continue;
            if (item.Uniqueness == ModuleUniqueness.PerVehicle && fits.Count() > 1)
                errors.Add($"{where}: '{fits.Key}' is fitted {fits.Count()} times; it is one per vehicle");
            else if (item.Uniqueness == ModuleUniqueness.PerMount)
                errors.AddRange(fits.GroupBy(fit => fit.Mount).Where(mount => mount.Count() > 1)
                    .Select(mount => $"{where}: '{fits.Key}' is fitted {mount.Count()} times at module mount {mount.Key}; it is one per module mount"));
        }
    }

    private static ContentItem? Item(string guid, ContentKind kind, string role, ContentCatalog content, string where, List<string> errors)
    {
        if (!content.TryGet(guid, out var item))
            errors.Add($"{where}: unknown {role} '{guid}'");
        else if (item.Kind != kind)
            errors.Add($"{where}: '{guid}' is not a {role}");
        else
            return item;
        return null;
    }

    private static void CheckEquipment(ContentItem item, string guid, IReadOnlyList<EquipmentMountSpec>? mounts, int index, string mountName, string where,
        List<string> errors)
    {
        if (mounts == null)
            return;
        if (index < 0 || index >= mounts.Count)
        {
            errors.Add($"{where}: {mountName} {index} doesn't exist; the chassis has {mounts.Count}");
            return;
        }

        var mount = mounts[index];
        if (mount.IsRemoved)
            errors.Add($"{where}: {mountName} {index} is removed and takes no weapon");
        else if (!Takes(mount.Types, item.Type))
            errors.Add($"{where}: {mountName} {index} takes {Either(mount.Types)} items, not '{guid}' ({item.Type})");
        else if (!Takes(mount.Sizes, item.Size))
            errors.Add($"{where}: {mountName} {index} takes {Either(mount.Sizes)} items, not '{guid}' ({item.Size})");
    }

    private static void CheckModules(int index, IReadOnlyList<ModuleFit> modules, ChassisMounts? mounts, ContentCatalog content, string where, List<string> errors)
    {
        var mount = mounts != null && index >= 0 && index < mounts.Modules.Count ? mounts.Modules[index] : null;
        var filled = new HashSet<int>();
        foreach (var module in modules)
        {
            if (Item(module.Item, ContentKind.Module, "module", content, where, errors) is not { } item || mounts == null)
                continue;
            if (mount == null)
            {
                errors.Add($"{where}: module mount {index} doesn't exist; the chassis has {mounts.Modules.Count}");
                continue;
            }

            var cost = Math.Max(1, item.SlotCost);
            if (mount.Types.Count > 0 && !Takes(mount.Types, item.Type))
                errors.Add($"{where}: module mount {index} takes {Either(mount.Types)} modules, not '{module.Item}' ({item.Type})");
            else if (module.Slot < 0 || module.Slot + cost > mount.Slots)
                errors.Add($"{where}: '{module.Item}' at module mount {index}, slot {module.Slot} needs {cost} slot(s); the mount has {mount.Slots}");
            else if (!Enumerable.Range(module.Slot, cost).All(filled.Add))
                errors.Add($"{where}: '{module.Item}' at module mount {index}, slot {module.Slot} overlaps another module");
        }
    }

    private static bool Takes(IReadOnlyList<string> allowed, string value) => allowed.Contains(value, StringComparer.OrdinalIgnoreCase);

    private static string Either(IReadOnlyList<string> values) => values.Count == 0 ? "no" : string.Join(" or ", values);
}
