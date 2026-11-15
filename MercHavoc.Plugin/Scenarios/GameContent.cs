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
        new(Resources.FindObjectsOfTypeAll<ItemData>()
            .Where(item => item != null && !string.IsNullOrEmpty(item.UnlockGuid))
            .Select(ToContent)
            .Where(content => content != null)
            .Select(content => content!));

    private static ContentItem? ToContent(ItemData item) => item switch
    {
        VehicleItemData vehicle => new ContentItem(vehicle.UnlockGuid, ContentKind.Vehicle,
            vehicle.WeaponMounts == null ? 0 : vehicle.WeaponMounts.Count,
            vehicle.ModulesMounts == null ? 0 : vehicle.ModulesMounts.Count),
        EquipmentItemData => new ContentItem(item.UnlockGuid, ContentKind.Equipment),
        ModuleItemData => new ContentItem(item.UnlockGuid, ContentKind.Module),
        _ => null
    };
}
