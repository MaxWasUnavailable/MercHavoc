using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Items;
using MercHavoc.Core.Derived;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Items;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>The game items currently loaded, as a content catalog keyed by <see cref="UnlockableData.UnlockGuid" />.</summary>
internal static class GameContent
{
    private static SupportCache? _support;

    /// <summary>
    ///     Builds the catalog from every loaded <see cref="ItemData" /> asset and the item variants in play
    ///     (<see cref="ItemVariants.All" />). The items are loaded from the title screen on, before any data manager exists.
    ///     With <paramref name="vanillaOnly" />, the catalog leaves out JSON-modded items (<see cref="IsVanilla" />).
    /// </summary>
    public static ContentCatalog Catalog(bool vanillaOnly = false)
    {
        var content = Catalog(GameItems.Load().All.Where(item => !ItemCopies.IsCopy(item) && (!vanillaOnly || IsVanilla(item))));
        return content.With(ItemVariants.All.Where(itemVariant => content.TryGet(itemVariant.Item, out _)));
    }

    /// <summary>The catalog of <paramref name="items" /> alone.</summary>
    public static ContentCatalog Catalog(IEnumerable<ItemData> items)
    {
        var modifierTypes = Enum.GetNames(typeof(MountModifier.MountModifierType)).Where(type => type != nameof(MountModifier.MountModifierType.None));
        return new ContentCatalog(items
            .Select(ToContent)
            .Where(content => content != null)
            .Select(content => content!), modifierTypes);
    }

    /// <summary>The loaded chassis the game ships, ordered by display name.</summary>
    public static IReadOnlyList<VehicleItemData> VanillaChassis() =>
        GameItems.Load().All.OfType<VehicleItemData>().Where(IsVanilla).OrderBy(GameItems.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Whether the game ships <paramref name="item" />, as opposed to a JSON vehicle mod (Workshop or local).</summary>
    public static bool IsVanilla(ItemData item) => !item.IsModded && !item.IsLocalMod;

    /// <summary>A function that gives a loaded item's display name, or the identifier itself for an unknown item.</summary>
    public static Func<string, string> Names() => GameItems.Load().Name;

    /// <summary>What <paramref name="item" /> is, or null for an item content files can't reference.</summary>
    public static ContentKind? KindOf(ItemData item) => item switch
    {
        VehicleItemData => ContentKind.Vehicle,
        EquipmentItemData => ContentKind.Equipment,
        ModuleItemData => ContentKind.Module,
        _ => null
    };

    /// <summary>
    ///     The test for the game's support items, which MercHavoc keeps out of the market, salvage and the vehicle
    ///     builder: equipment of a type no chassis's weapon mount takes.
    /// </summary>
    public static Func<ItemData, bool> IsSupport()
    {
        var loaded = GameItems.Load();
        if (_support?.Items == loaded)
            return _support.Test;
        var test = SupportTest(loaded.All);
        _support = new SupportCache(loaded, test);
        return test;
    }

    /// <summary>The test for a support item (<see cref="IsSupport()" />) among the chassis and equipment of <paramref name="loaded" />.</summary>
    public static Func<ItemData, bool> SupportTest(IEnumerable<ItemData> loaded)
    {
        var items = loaded.ToList();
        var weaponTypes = items.OfType<VehicleItemData>()
            .SelectMany(vehicle => vehicle.WeaponMounts ?? [])
            .SelectMany(mount => mount == null ? [] : TypeNames(mount.AllowedTypes))
            .ToHashSet();
        var supportTypes = items.OfType<EquipmentItemData>()
            .Select(item => TypeName(item.ItemType))
            .Where(type => type != "" && !weaponTypes.Contains(type))
            .ToHashSet();
        return item => item is EquipmentItemData && supportTypes.Contains(TypeName(item.ItemType));
    }

    /// <summary>The test for the identifier of a support item (<see cref="IsSupport()" />); an unknown identifier isn't one.</summary>
    public static Func<string, bool> IsSupportGuid()
    {
        var items = GameItems.Load();
        var isSupport = IsSupport();
        return guid => items.Find(guid) is { } item && isSupport(item);
    }

    private sealed class SupportCache(GameItems items, Func<ItemData, bool> test)
    {
        public GameItems Items { get; } = items;
        public Func<ItemData, bool> Test { get; } = test;
    }

    private static ContentItem? ToContent(ItemData item) => item switch
    {
        VehicleItemData vehicle => new ContentItem(vehicle.UnlockGuid, ContentKind.Vehicle, Mounts: Mounts(vehicle), Modded: !IsVanilla(vehicle)),
        EquipmentItemData equipment => new ContentItem(item.UnlockGuid, ContentKind.Equipment, TypeName(item.ItemType), equipment.Size.ToString()),
        ModuleItemData module => new ContentItem(item.UnlockGuid, ContentKind.Module, TypeName(item.ItemType), SlotCost: module.SlotCost,
            Uniqueness: ModuleEffects.Uniqueness(module.Uniqueness)),
        _ => null
    };

    /// <summary>The stats of the installed JSON-modded chassis that derived content is worked out from (<see cref="ModdedUnits" />), ordered by display name.</summary>
    public static IReadOnlyList<ChassisProfile> ModdedChassis() =>
        GameItems.Load().All.OfType<VehicleItemData>().Where(vehicle => !IsVanilla(vehicle) && !string.IsNullOrEmpty(vehicle.UnlockGuid))
            .OrderBy(GameItems.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(vehicle => new ChassisProfile(vehicle.UnlockGuid, GameItems.DisplayName(vehicle), Movement(vehicle), vehicle.MaxHealth,
                (int)Math.Round(vehicle.MaxArmor), Mounts(vehicle)))
            .ToList();

    // By the move controller of the chassis's prefab, which a modded vehicle gets from the base prefab of its type.
    private static MovementClass Movement(VehicleItemData vehicle)
    {
        var prefab = vehicle.ItemPrefab;
        if (prefab == null)
            return MovementClass.Other;
        if (prefab.GetComponentInChildren<P_WheeledMoveController>(true) != null)
            return MovementClass.Wheeled;
        if (prefab.GetComponentInChildren<P_TankMoveController>(true) != null)
            return MovementClass.Tracked;
        return prefab.GetComponentInChildren<P_WalkerMoveController>(true) != null ? MovementClass.Walker : MovementClass.Other;
    }

    private static ChassisMounts Mounts(VehicleItemData vehicle) => new(
        (vehicle.WeaponMounts ?? []).Select(mount => mount == null ? new EquipmentMountSpec([], []) : Mount(mount)).ToList(),
        (vehicle.ModulesMounts ?? []).Select(ModuleMount).ToList());

    private static EquipmentMountSpec Mount(EquipmentMount mount) =>
        new((mount.AllowedSizes ?? []).Select(size => size.ToString()).ToList(), TypeNames(mount.AllowedTypes),
            (mount.Modifiers ?? []).Where(modifier => modifier != null && modifier.ModifierType != MountModifier.MountModifierType.None)
            .Select(modifier => new MountModifierSpec(modifier.ModifierType.ToString(), modifier.ModifierAmount)).ToList());

    private static ModuleMountSpec ModuleMount(ModulesMount? mount)
    {
        var type = mount?.ModuleMountType;
        return new ModuleMountSpec(mount == null ? 0 : Math.Max(0, mount.ModuleSlots), type == null ? [] : TypeNames(type.AllowedModuleTypes),
            type == null ? "" : type.TypeName ?? "");
    }

    private static IReadOnlyList<string> TypeNames(IEnumerable<ItemTypeData>? types) =>
        (types ?? []).Select(TypeName).Where(name => name != "").ToList();

    private static string TypeName(ItemTypeData? type) => type == null ? "" : type.TypeName ?? "";
}
