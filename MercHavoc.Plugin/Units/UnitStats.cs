using System;
using System.Collections.Generic;
using Helper;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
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
    ///     (<c>ModifierHelperClass.CalculateMax*</c>), and the top speed by the builder's formula (engine force over the
    ///     loaded weight times the body's linear damping) scaled by its speed traits, which the builder doesn't show but
    ///     the spawned unit has (<see cref="UnitSpeed" />). Null when the game lacks its chassis.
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
            var speed = TopSpeed(chassis.ItemPrefab, loadout.TotalWeight) * TraitRules.Factor(traits, TraitEffectKind.Speed);
            return new UnitStats(ModifierHelperClass.CalculateMaxHealth(loadout), ModifierHelperClass.CalculateMaxArmor(loadout),
                ModifierHelperClass.CalculateMaxShield(loadout), (float)Math.Round(speed, 1));
        }
        finally
        {
            Object.Destroy(loadout);
        }
    }

    private static double TopSpeed(GameObject prefab, float weight)
    {
        var walker = prefab.GetComponentInChildren<P_WalkerMoveController>(true);
        var tank = prefab.GetComponentInChildren<P_TankMoveController>(true);
        var wheeled = prefab.GetComponentInChildren<P_WheeledMoveController>(true);
        var force = walker != null ? walker.EngineForce : tank != null ? tank.Acceleration : wheeled != null ? wheeled.Acceleration : 0f;
        var mover = prefab.GetComponentInChildren<P_MoveController>(true);
        var body = mover != null && mover.Rb != null ? mover.Rb : prefab.GetComponentInChildren<Rigidbody2D>(true);
        var damping = body == null ? 0f : body.linearDamping;
        return weight <= 0f || damping <= 0f ? 0 : force / (weight * damping) * 3.6;
    }
}
