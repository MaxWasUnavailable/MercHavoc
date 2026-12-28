using System;
using System.Collections.Generic;
using System.Linq;
using Helper;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Scenarios;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>A unit's key stats as fitted.</summary>
internal sealed class UnitStats(int health, float armor, float shield, float speed, float weight, IReadOnlyDictionary<VehicleModifier.VehicleModifierType, float> modifiers)
{
    /// <summary>The most health, as the vehicle builder shows it.</summary>
    public int Health { get; } = health;

    /// <summary>The most armor.</summary>
    public float Armor { get; } = armor;

    /// <summary>The most shield.</summary>
    public float Shield { get; } = shield;

    /// <summary>The top speed in km/h, rounded to a tenth.</summary>
    public float Speed { get; } = speed;

    /// <summary>The weight with everything fitted.</summary>
    public float Weight { get; } = weight;

    /// <summary>The vehicle modifiers of <paramref name="type" />, the chassis's own, its traits' and its modules', added up; 0 without any.</summary>
    public float Modifier(VehicleModifier.VehicleModifierType type) => modifiers.TryGetValue(type, out var amount) ? amount : 0f;

    /// <summary>
    ///     The stats of <paramref name="chassis" /> with <paramref name="loadout" /> on <paramref name="vehicle" />, a unit's or a
    ///     build's own vehicle data (<see cref="UnitVehicles" />), so its traits count: health, armor, shield and modifiers as
    ///     the vehicle builder computes them (<c>ModifierHelperClass</c>), and the top speed at the loaded weight from the
    ///     chassis's drive with its speed <paramref name="traits" />, as the spawned unit has it (<see cref="UnitSpeed" />).
    ///     Null for a chassis without a vehicle.
    /// </summary>
    public static UnitStats? Of(VehicleItemData chassis, VehicleItemData vehicle, UnitLoadout loadout, IReadOnlyList<Trait> traits, GameItems items)
    {
        if (chassis.ItemPrefab == null)
            return null;

        var fitted = UnitLoadouts.Build(vehicle, loadout, items.All);
        try
        {
            var speed = UnitSpeed.ChassisDrive(chassis.ItemPrefab) is { } drive ? UnitSpeed.Of(traits, drive).TopSpeed(fitted.TotalWeight) : 0f;
            var modifiers = ((VehicleModifier.VehicleModifierType[])Enum.GetValues(typeof(VehicleModifier.VehicleModifierType)))
                .ToDictionary(type => type, type => ModifierHelperClass.GetTotalVehicleModifier(fitted, type).ModifierAmount);
            return new UnitStats(ModifierHelperClass.CalculateMaxHealth(fitted), ModifierHelperClass.CalculateMaxArmor(fitted),
                ModifierHelperClass.CalculateMaxShield(fitted), speed, fitted.TotalWeight, modifiers);
        }
        finally
        {
            Object.Destroy(fitted);
        }
    }
}
