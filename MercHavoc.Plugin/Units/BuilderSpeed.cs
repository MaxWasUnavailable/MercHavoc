using MercHavoc.Common.Requirements;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The vehicle builder's top speed stat of the active unit with its speed traits. The game computes the stat from the
///     chassis prefab's engine force (<c>VehiclePropertyListSetter.CalculateVehicleSpeed</c>), which speed traits don't
///     change (<see cref="UnitSpeed" /> scales the spawned vehicle's), so the stat and its weight modifier are set again
///     from the unit's drive, in the game's format.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._speedProperty))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._playerLoadoutData))]
internal static class BuilderSpeed
{
    /// <summary>The self-check feature of the builder's speed stat.</summary>
    public const string FeatureName = "Builder speed traits";

    /// <summary>Sets the speed stat of <paramref name="stats" /> for <paramref name="vehicle" /> when it is the active unit's chassis and the unit has speed traits.</summary>
    public static void Show(VehiclePropertyListSetter stats, VehicleItemData vehicle)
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
