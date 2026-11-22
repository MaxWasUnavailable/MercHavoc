using System.Collections.Generic;
using Helper;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.Scenarios;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>A unit's key stats as fitted.</summary>
internal sealed class UnitStats(int health, float armor, float shield, float speed)
{
    /// <summary>The most health, as the vehicle builder shows it.</summary>
    public int Health { get; } = health;

    /// <summary>The most armor.</summary>
    public float Armor { get; } = armor;

    /// <summary>The most shield.</summary>
    public float Shield { get; } = shield;

    /// <summary>The top speed in km/h, rounded to a tenth.</summary>
    public float Speed { get; } = speed;

    /// <summary>
    ///     The stats of <paramref name="unit" /> with its loadout on its own vehicle data (<see cref="UnitVehicles" />),
    ///     so its traits count: health, armor and shield as the vehicle builder computes them
    ///     (<c>ModifierHelperClass.CalculateMax*</c>), and the top speed at the loaded weight from the chassis's drive with
    ///     its speed traits, as the spawned unit has it (<see cref="UnitSpeed" />). Null when the game lacks its chassis.
    /// </summary>
    public static UnitStats? Of(UnitInstance unit, GameItems items) =>
        items.Find(unit.Chassis) is VehicleItemData chassis ? Of(chassis, UnitVehicles.For(unit, chassis), unit.Loadout, unit.Changes.Traits, items) : null;

    /// <summary>
    ///     The stats of a unit built as <paramref name="variant" />, with its loadout on its vehicle data, as
    ///     <see cref="Of(UnitInstance, GameItems)" />. Null when the game lacks its chassis.
    /// </summary>
    public static UnitStats? Of(Variant variant, GameItems items) =>
        items.Find(variant.Chassis) is VehicleItemData chassis ? Of(chassis, UnitVehicles.For(variant, chassis), variant.Loadout, variant.Changes.Traits, items) : null;

    private static UnitStats? Of(VehicleItemData chassis, VehicleItemData vehicle, UnitLoadout fitted, IReadOnlyList<Trait> traits, GameItems items)
    {
        if (chassis.ItemPrefab == null)
            return null;

        var loadout = UnitLoadouts.Build(vehicle, fitted, items.All);
        try
        {
            var speed = UnitSpeed.ChassisDrive(chassis.ItemPrefab) is { } drive ? UnitSpeed.Of(traits, drive).TopSpeed(loadout.TotalWeight) : 0f;
            return new UnitStats(ModifierHelperClass.CalculateMaxHealth(loadout), ModifierHelperClass.CalculateMaxArmor(loadout),
                ModifierHelperClass.CalculateMaxShield(loadout), speed);
        }
        finally
        {
            Object.Destroy(loadout);
        }
    }
}
