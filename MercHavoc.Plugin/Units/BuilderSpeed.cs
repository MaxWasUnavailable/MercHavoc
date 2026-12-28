using System;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The vehicle builder's top speed stat, in km/h and of the active unit with its speed traits. The game shows a bare
///     number, computed from the chassis prefab's engine force (<c>VehiclePropertyListSetter.CalculateVehicleSpeed</c>), which
///     speed traits don't change (<see cref="UnitSpeed" /> scales the spawned vehicle's), so for a unit with them the stat and
///     its weight modifier are set again from the unit's drive.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._speedProperty))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._playerLoadoutData))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._valueText))]
internal static class BuilderSpeed
{
    /// <summary>The self-check feature of the builder's speed stat.</summary>
    public const string FeatureName = "Builder speed traits";

    // Smaller than the number, so a speed of three digits stays clear of its weight modifier.
    private const string Unit = $"<size=85%> {MercText.SpeedUnit}</size>";

    /// <summary>Sets the speed stat of <paramref name="stats" />, which the game has just set for <paramref name="vehicle" />.</summary>
    public static void Show(VehiclePropertyListSetter stats, VehicleItemData vehicle)
    {
        SetTraits(stats, vehicle);
        var speed = stats._speedProperty == null ? null : stats._speedProperty._valueText;
        if (speed != null && !speed.text.EndsWith(Unit, StringComparison.Ordinal))
            speed.text += Unit;
    }

    // Sets the stat again when the vehicle is the active unit's chassis and the unit has speed traits.
    private static void SetTraits(VehiclePropertyListSetter stats, VehicleItemData vehicle)
    {
        var unit = UnitBay.ActiveUnit;
        var loadout = stats._playerLoadoutData;
        var property = stats._speedProperty;
        if (unit == null || vehicle == null || vehicle.UnlockGuid != unit.Chassis || vehicle.ItemPrefab == null || loadout == null || property == null)
            return;

        if (UnitSpeed.ChassisDrive(vehicle.ItemPrefab) is not { } stock)
            return;

        var drive = UnitSpeed.Of(unit.Changes.Traits, stock);
        if (drive == stock)
            return;

        var change = drive.WeightChange(loadout.TotalWeight, loadout.VehicleWeight);
        property.SetPropertyValue(drive.TopSpeed(loadout.TotalWeight).ToString("0.0"));
        property.SetModifierValue(change > 0f ? $"(+{change:0.0})" : change < 0f ? $"({change:0.0})" : "");
    }
}
