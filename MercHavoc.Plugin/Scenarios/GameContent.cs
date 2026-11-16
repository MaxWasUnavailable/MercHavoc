using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using UnityEngine;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>The game items currently loaded, as a content catalog keyed by <see cref="UnlockableData.UnlockGuid" />.</summary>
internal static class GameContent
{
    /// <summary>
    ///     Builds the catalog from every loaded <see cref="ItemData" /> asset. The items are loaded from the title screen
    ///     on, before any data manager exists.
    /// </summary>
    public static ContentCatalog Catalog() =>
        new(Items()
            .Select(ToContent)
            .Where(content => content != null)
            .Select(content => content!));

    /// <summary>A function that gives a loaded item's display name, or the identifier itself for an unknown item.</summary>
    public static Func<string, string> Names()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Items())
            names.TryAdd(item.UnlockGuid, item.ItemName);
        return guid => names.TryGetValue(guid, out var name) ? name : guid;
    }

    /// <summary>What <paramref name="item" /> is, or null for an item content files can't reference.</summary>
    public static ContentKind? KindOf(ItemData item) => item switch
    {
        VehicleItemData => ContentKind.Vehicle,
        EquipmentItemData => ContentKind.Equipment,
        ModuleItemData => ContentKind.Module,
        _ => null
    };

    private static IEnumerable<ItemData> Items() =>
        Resources.FindObjectsOfTypeAll<ItemData>().Where(item => item != null && !string.IsNullOrEmpty(item.UnlockGuid));

    private static ContentItem? ToContent(ItemData item) => item switch
    {
        VehicleItemData vehicle => new ContentItem(vehicle.UnlockGuid, ContentKind.Vehicle,
            vehicle.WeaponMounts == null ? 0 : vehicle.WeaponMounts.Count,
            vehicle.ModulesMounts == null ? 0 : vehicle.ModulesMounts.Count),
        _ => KindOf(item) is { } kind ? new ContentItem(item.UnlockGuid, kind) : null
    };
}
