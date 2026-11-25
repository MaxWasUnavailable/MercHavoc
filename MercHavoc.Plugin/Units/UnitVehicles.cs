using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Items;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.UI.Native;
using Newtonsoft.Json;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The vehicle data a unit, or an enemy built from a variant, is fitted and spawned with. One on a stock chassis uses
///     the chassis's shared <see cref="VehicleItemData" />; one whose mounts differ or whose traits change vehicle data
///     (<see cref="ChassisChanges.ChangesVehicleData" />) uses a runtime copy of it with those mounts replaced and the
///     traits applied (<see cref="VehicleTraits" />), so the shared chassis, which the game and other units use, never
///     changes. A copy keeps the chassis's <see cref="UnlockableData.UnlockGuid" />, prefab and pictures, so everything
///     keyed by the chassis (loadout selections, section maps, pictures, salvage) treats it as the chassis. Vehicles with
///     the same changes share a copy. Copies aren't game content: they are registered with <see cref="ItemCopies" />, so
///     lookups over the loaded items leave them out.
/// </summary>
internal static class UnitVehicles
{
    private static readonly Dictionary<string, VehicleItemData> Copies = new();
    private static ILogger _logger = null!;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        MenuTabs.Installed += () =>
        {
            LoadedTypes<ItemTypeData>.Prepare();
            LoadedTypes<ModuleMountTypeData>.Prepare();
        };
    }

    /// <summary>
    ///     The vehicle data <paramref name="unit" /> uses on <paramref name="chassis" />: the chassis itself when its
    ///     vehicle data is the chassis's, else the copy with its mounts and traits. A mount type the game doesn't have
    ///     keeps the chassis's mount, with a warning; a trait effect that can't be applied is left out, with an error.
    /// </summary>
    public static VehicleItemData For(UnitInstance unit, VehicleItemData chassis) => For(unit.Changes, chassis, unit.Variant ?? $"unit {unit.Id}");

    /// <summary>
    ///     The vehicle data an enemy built from <paramref name="variant" /> uses on <paramref name="chassis" />, as
    ///     <see cref="For(UnitInstance, VehicleItemData)" /> for a unit with the variant's changes.
    /// </summary>
    public static VehicleItemData For(Variant variant, VehicleItemData chassis) => For(variant.Changes, chassis, variant.Id);

    private static VehicleItemData For(ChassisChanges changes, VehicleItemData chassis, string label)
    {
        if (!changes.ChangesVehicleData)
            return chassis;

        var key = $"{chassis.UnlockGuid}|{JsonConvert.SerializeObject(changes.WeaponMounts)}|{JsonConvert.SerializeObject(changes.ModuleMounts)}|" +
                  JsonConvert.SerializeObject(changes.Traits.Select(trait => trait.Effects.Where(effect => effect.ChangesVehicleData)));
        if (Copies.TryGetValue(key, out var copy) && copy != null)
            return copy;

        copy = Object.Instantiate(chassis);
        copy.name = $"{chassis.name} (MercHavoc {label})";
        copy.hideFlags = HideFlags.DontUnloadUnusedAsset;
        foreach (var mount in changes.WeaponMounts.Where(m => m.Mount >= 0 && m.Mount < (copy.WeaponMounts?.Count ?? 0)))
            copy.WeaponMounts[mount.Mount] = WeaponMount(mount.Spec, copy.WeaponMounts[mount.Mount]);
        foreach (var mount in changes.ModuleMounts.Where(m => m.Mount >= 0 && m.Mount < (copy.ModulesMounts?.Count ?? 0)))
            copy.ModulesMounts[mount.Mount] = ModuleMount(mount.Spec, copy.ModulesMounts[mount.Mount], chassis);
        VehicleTraits.Apply(copy, changes.Traits, _logger);
        Copies[key] = copy;
        ItemCopies.Add(copy);
        return copy;
    }

    private static EquipmentMount WeaponMount(EquipmentMountSpec spec, EquipmentMount stock) =>
        new()
        {
            AllowedSizes = spec.Sizes.Select(size => (P_EquipmentClassifications.Size)Enum.Parse(typeof(P_EquipmentClassifications.Size), size, true)).ToList(),
            AllowedTypes = spec.Types
                .Select(name => LoadedTypes<ItemTypeData>.Find(type => string.Equals(type.TypeName, name, StringComparison.OrdinalIgnoreCase)))
                .OfType<ItemTypeData>()
                .ToList(),
            Modifiers = spec.Modifiers
                .Select(modifier => new MountModifier
                {
                    ModifierType = (MountModifier.MountModifierType)Enum.Parse(typeof(MountModifier.MountModifierType), modifier.Type, true),
                    ModifierAmount = (float)modifier.Amount
                })
                .ToList(),
            PreviewPosition = stock.PreviewPosition
        };

    private static ModulesMount ModuleMount(ModuleMountSpec spec, ModulesMount stock, VehicleItemData chassis)
    {
        var type = LoadedTypes<ModuleMountTypeData>.Find(t => string.Equals(t.TypeName, spec.MountType, StringComparison.OrdinalIgnoreCase));
        if (type == null)
        {
            _logger.Warn($"{chassis.ItemName}: the game has no module mount type '{spec.MountType}'; the mount keeps its type");
            type = stock.ModuleMountType;
        }

        return new ModulesMount { ModuleMountType = type, ModuleSlots = spec.Slots, PreviewPosition = stock.PreviewPosition };
    }

    // The game's type data of one kind, searched for while the menu loads, as that takes tens of milliseconds, and again
    // when one isn't found.
    private static class LoadedTypes<T> where T : Object
    {
        private static T[] _types = [];

        public static void Prepare()
        {
            if (_types.Length == 0 || _types.Any(type => type == null))
                _types = Resources.FindObjectsOfTypeAll<T>();
        }

        public static T? Find(Func<T, bool> matches)
        {
            if (Match() is { } known)
                return known;
            _types = Resources.FindObjectsOfTypeAll<T>();
            return Match();

            T? Match() => _types.FirstOrDefault(type => type != null && matches(type));
        }
    }
}
