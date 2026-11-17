using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The force's variant units (<see cref="ForceUnit" />).
/// </summary>
/// <remarks>
///     A variant unit spawns as an enemy-side player vehicle (<see cref="EnemyVehicles.Spawn" />) at a clear spot near its
///     copy's spawn point, or where its drop pod opened, and stands in its copy as a group of its own: its root carries
///     its <see cref="AiVehicle" />, which <see cref="EnemyUnits" /> counts, so it counts for destroyed copies, respawns,
///     targets, the living-unit cap, kills and salvage as a game unit does. Each vehicle engages
///     (<see cref="AiOrder.Engage" />) and follows a goal of its own when no opponent is in reach: the goal stays at its
///     spawn spot for <see cref="ForceOrder.Defend" />, so it holds that ground; the hunt and assault steering move the
///     goals of <see cref="ForceOrder.Hunt" />, <see cref="ForceOrder.Reinforce" /> and <see cref="ForceOrder.Assault" />
///     copies, and of escorts once their convoy is gone, as they send game units. Convoy and escort orders don't steer
///     vehicles otherwise.
/// </remarks>
internal sealed partial class ForceDirector
{
    private sealed partial class Field
    {
        // Spawns the variant near at as an enemy vehicle with a goal at its spot; null, with an error, when it can't.
        private GameObject? SpawnVariant(string id, Vector2 at)
        {
            if (UnitVariants.Current.Find(id) is not { } variant)
            {
                Warn($"Force '{Force.Id}': variant '{id}' isn't available; it isn't spawned");
                return null;
            }

            try
            {
                var vehicle = EnemyVehicles.Spawn(variant, AiVehicles.FreeSpotNear(at));
                var goal = new GameObject("MercHavoc force goal").transform;
                goal.SetParent(vehicle.transform, false);
                goal.position = vehicle.Position;
                vehicle.Leader = goal;
                vehicle.Command(AiOrder.Engage);
                return vehicle.gameObject;
            }
            catch (Exception e)
            {
                _logger.Error($"Force '{Force.Id}': could not spawn variant '{id}'", e);
                return null;
            }
        }

        // The prefab a unit of the force spawns: its unit group's, or a variant's chassis's; null when it has none.
        private GameObject? Prefab(string unit)
        {
            if (ForceUnit.Variant(unit) is not { } id)
                return _data.TryGetValue(unit, out var data) ? data.Prefab : null;
            try
            {
                return UnitVariants.Current.Find(id) is { } variant ? EnemyVehicles.Chassis(variant).ItemPrefab : null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        // The copy's vehicles still in the fight.
        private IEnumerable<AiVehicle> Vehicles(ForceCopy copy) =>
            (_groups.TryGetValue(copy.Id, out var groups) ? groups : [])
            .Where(g => g != null)
            .Select(g => g.GetComponent<AiVehicle>())
            .Where(v => v != null && EnemyUnits.Fighting(v));

        // Moves the goals of the copy's vehicles to points around target.
        private void SteerVehicles(ForceCopy copy, Vector2 target, float spread)
        {
            foreach (var vehicle in Vehicles(copy).Where(v => v.Leader != null))
                vehicle.Leader!.position = target + Random.insideUnitCircle * spread;
        }
    }
}
