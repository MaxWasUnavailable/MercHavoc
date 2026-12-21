using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Derived;
using MercHavoc.Core.Economy;
using MercHavoc.Plugin.Units;
using UnityEngine;
using UnityEngine.Localization;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     What the market filters each kind of item by, after its kind (<see cref="MarketFilter" />): a chassis by its movement kind
///     (<see cref="Movement" />, as the roster's filter) and its tier from pooled health and armor
///     (<see cref="DerivedRules.Tier" />), a weapon by its item type and size, a module by its item type and slot cost.
///     Types and sizes are named as the game's stat card names them: a type by its <see cref="ItemTypeData" />, a size
///     by the property the card shows for it (<see cref="ItemInformationPanel_WeaponProperties.GetSizePropertyData" />, of the
///     card's template in <see cref="NativeTemplates" />), or by its own name without the card.
/// </summary>
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._portablePropertyData))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._smallPropertyData))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._mediumPropertyData))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._largePropertyData))]
[RequiresMember(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties._titanPropertyData))]
internal sealed class MarketFacets
{
    private readonly Movement _movement = Units.Movement.Load();
    private readonly ItemInformationPanel_WeaponProperties? _card = Features.IsEnabled(typeof(MarketFacets)) && NativeTemplates.Current is { } templates
        ? templates.ItemInformation.GetComponent<ItemInformationPanel>().WeaponProperties
        : null;

    /// <summary>The number of facets of each kind of item.</summary>
    public const int KindFacets = 2;

    /// <summary>The name of <paramref name="kind" /> as its section and the kinds' filter show it.</summary>
    public static string Label(ListingKind kind) => kind switch
    {
        ListingKind.Unit => "Units",
        ListingKind.Weapon => "Weapons",
        ListingKind.Module => "Modules",
        _ => "Pieces"
    };

    /// <summary>
    ///     The names of the facets of the kind labelled <paramref name="kind" /> (<see cref="Label" />), by facet, as their
    ///     "All" entries show them; a chassis piece has its chassis's.
    /// </summary>
    public static IReadOnlyList<string> NamesOf(string kind) => kind switch
    {
        "Weapons" => ["Types", "Sizes"],
        "Modules" => ["Types", "Slots"],
        _ => ["Types", "Tiers"]
    };

    /// <summary>The values of <paramref name="item" /> for the facets of its kind; null for one it has none for, or an unloaded item.</summary>
    public IReadOnlyList<FacetValue?> Of(ItemData? item) => item switch
    {
        VehicleItemData vehicle => [MovementOf(vehicle), Tier(vehicle)],
        EquipmentItemData equipment => [Type(equipment), Size(equipment.Size)],
        ModuleItemData module => [Type(module), new FacetValue(module.SlotCost == 1 ? "1 Slot" : $"{module.SlotCost} Slots", module.SlotCost)],
        _ => []
    };

    private FacetValue? MovementOf(VehicleItemData vehicle) =>
        _movement.Of(vehicle) is var kind and not MovementKind.Other ? new FacetValue(kind.ToString(), (int)kind) : null;

    private static FacetValue Tier(VehicleItemData vehicle)
    {
        var tier = DerivedRules.Tier(vehicle.MaxHealth + (int)Math.Round(vehicle.MaxArmor));
        return new FacetValue($"Tier {tier}", tier);
    }

    // Types come in alphabetical order.
    private static FacetValue? Type(ItemData item)
    {
        var type = item.ItemType;
        var name = type == null ? "" : Shown(type.LocalizedString, type.TypeName);
        return name == "" ? null : new FacetValue(name, 0);
    }

    private FacetValue Size(P_EquipmentClassifications.Size size)
    {
        var property = _card == null
            ? null
            : size switch
            {
                P_EquipmentClassifications.Size.Portable => _card._portablePropertyData,
                P_EquipmentClassifications.Size.Light => _card._smallPropertyData,
                P_EquipmentClassifications.Size.Medium => _card._mediumPropertyData,
                P_EquipmentClassifications.Size.Heavy => _card._largePropertyData,
                _ => _card._titanPropertyData
            };
        var name = property == null ? "" : Shown(property.LocalizedDefaultValueString, property.DefaultValue);
        return new FacetValue(name == "" ? size.ToString() : name, (int)size);
    }

    // The localized text, else the fallback, else empty.
    private static string Shown(LocalizedString? localized, string? fallback)
    {
        try
        {
            if (localized is { IsEmpty: false } && localized.GetLocalizedString() is { Length: > 0 } shown)
                return shown;
        }
        catch (Exception)
        {
            // An unresolved localisation leaves the fallback.
        }

        return fallback ?? "";
    }
}
