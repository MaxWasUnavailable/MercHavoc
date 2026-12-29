using System;
using MercHavoc.Allies;
using MercHavoc.Common.Units;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Spawns the vehicles a faction fields as AI vehicles on either side. One is built as a unit of its variant is: on the
///     vehicle data with the variant's mounts and traits (<see cref="UnitVehicles" />), a copy apart from the shared chassis,
///     with its speed traits and its modules' abilities applied (<see cref="UnitSpeed" />, <see cref="UnitAbilities" />).
/// </summary>
internal static class VariantVehicles
{
    /// <summary>
    ///     Spawns <paramref name="variant" /> on <paramref name="side" /> at <paramref name="position" />, driven as
    ///     <paramref name="behaviour" /> says and following <paramref name="leader" /> if one is given;
    ///     <paramref name="role" /> ("Enemy", "Allied") names it in the log. The damage it deals is multiplied by
    ///     <paramref name="damage" /> (<see cref="AiVehicle.ScaleDamage" />, the fielding faction's
    ///     <see cref="Faction.VehicleDamage" />); when that fails it keeps its full damage, with a warning. A vehicle whose
    ///     speed traits fail is removed before the exception propagates.
    /// </summary>
    /// <exception cref="InvalidOperationException">AI vehicles are unavailable, or the game lacks the variant's chassis.</exception>
    public static AiVehicle Spawn(Variant variant, Vector2 position, UnitSide side, Transform? leader, IAiBehaviour behaviour, double damage, string role)
    {
        var chassis = EnemyVehicles.Chassis(variant);
        var loadout = UnitLoadouts.Build(UnitVehicles.For(variant, chassis), variant.Loadout, GameItems.Load().All);
        var name = $"MercHavoc {role.ToLowerInvariant()} {variant.Name}";
        loadout.name = name;
        var vehicle = AiVehicles.Spawn(loadout, position, side, leader, $"{name} ({chassis.ItemName})", behaviour);
        try
        {
            UnitSpeed.Apply(vehicle.gameObject, variant.Changes.Traits, $"{role} {variant.Name}");
        }
        catch
        {
            Object.Destroy(vehicle.gameObject);
            throw;
        }

        UnitAbilities.Apply(vehicle.gameObject, vehicle.Health, vehicle.Loadout, $"{role} {variant.Name}");
        ScaleDamage(vehicle, damage, role);
        return vehicle;
    }

    private static void ScaleDamage(AiVehicle vehicle, double factor, string role)
    {
        try
        {
            MercHavocPlugin.Log.Info($"{role} vehicle {vehicle.name}: damage x{factor:0.###} on {vehicle.ScaleDamage(factor)}");
        }
        catch (InvalidOperationException e)
        {
            MercHavocPlugin.Log.Warn($"{role} vehicle {vehicle.name} keeps its full damage: {e.Message}");
        }
    }
}
