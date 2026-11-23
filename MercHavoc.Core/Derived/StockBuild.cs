using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Derived;

/// <summary>An item a stock build may fit, with its market price.</summary>
/// <param name="Item">The item.</param>
/// <param name="Price">Its price in Scrip.</param>
public sealed record StockItem(ContentItem Item, int Price);

/// <summary>
///     The generated stock loadout of a chassis: every weapon mount takes the cheapest item that fits it, and every
///     module mount is filled slot by slot with the cheapest modules that fit, each module at most once per build, so a
///     module's uniqueness rule never applies. Prices decide, ties go to the identifier, so a build is the same each time.
/// </summary>
public static class StockBuild
{
    /// <summary>
    ///     The loadout for <paramref name="mounts" /> from <paramref name="items" />, item variants left out. A mount nothing
    ///     fits stays empty; weapons are not grouped, so the game's default grouping applies.
    /// </summary>
    public static UnitLoadout Generate(ChassisMounts mounts, IEnumerable<StockItem> items)
    {
        var cheapest = items.Where(item => item.Item.Base == null).OrderBy(item => item.Price).ThenBy(item => item.Item.Guid, StringComparer.Ordinal).Select(item => item.Item).ToList();
        var weapons = cheapest.Where(item => item.Kind == ContentKind.Equipment).ToList();
        var modules = cheapest.Where(item => item.Kind == ContentKind.Module).ToList();

        var fits = new List<WeaponFit>();
        for (var index = 0; index < mounts.Weapons.Count; index++)
        {
            var mount = mounts.Weapons[index];
            if (weapons.FirstOrDefault(item => Takes(mount.Types, item.Type) && Takes(mount.Sizes, item.Size)) is { } weapon)
                fits.Add(new WeaponFit(index, weapon.Guid));
        }

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var placed = new List<ModuleFit>();
        for (var index = 0; index < mounts.Modules.Count; index++)
        {
            var mount = mounts.Modules[index];
            for (var slot = 0; slot < mount.Slots;)
            {
                var module = modules.FirstOrDefault(item => !used.Contains(item.Guid) && (mount.Types.Count == 0 || Takes(mount.Types, item.Type)) &&
                                                            slot + Math.Max(1, item.SlotCost) <= mount.Slots);
                if (module == null)
                    break;
                used.Add(module.Guid);
                placed.Add(new ModuleFit(index, slot, module.Guid));
                slot += Math.Max(1, module.SlotCost);
            }
        }

        return new UnitLoadout(fits, placed, []);
    }

    private static bool Takes(IReadOnlyList<string> allowed, string value) => allowed.Contains(value, StringComparer.OrdinalIgnoreCase);
}
