using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The force's variant units (<see cref="ForceUnit" />).
/// </summary>
/// <remarks>
///     <para>
///         A variant unit spawns as an enemy-side player vehicle (<see cref="EnemyVehicles.Spawn" />) at a clear spot near
///         its copy's spawn point, or where its drop pod opened, dealing its damage times the contract target's
///         <see cref="Faction.VehicleDamage" /> and fighting at its <see cref="Faction.FightingDistanceOf" />, and stands in its copy as a group of its own: its root
///         carries its <see cref="AiVehicle" />, which <see cref="EnemyUnits" /> counts, so it counts for destroyed copies,
///         respawns, targets, the living-unit cap, kills and salvage as a game unit does.
///     </para>
///     <para>
///         Each vehicle engages (<see cref="AiOrder.Engage" />) and follows a goal of its own when no opponent is in reach:
///         an object at the scene's root, apart from the vehicle. The goal stays at its spawn spot for
///         <see cref="ForceOrder.Defend" />, so the vehicle returns to that ground once its opponent is gone, and stands
///         round its copy's post for <see cref="ForceOrder.Guard" />, <see cref="ForceOrder.Hold" /> and
///         <see cref="ForceOrder.Patrol" /> (the posts part, which has a holding one stay there); the hunt
///         and assault steering move the goals of <see cref="ForceOrder.Hunt" />, <see cref="ForceOrder.Reinforce" /> and
///         <see cref="ForceOrder.Assault" /> copies, and of escorts that hunt, as they send game units.
///         The vehicles of convoys and escorts drive to their goals without engaging (the convoy part). A goal goes when its
///         vehicle is destroyed or stood
///         down, and every goal when the force stops being fielded.
///     </para>
///     <para>
///         A variant that fails to spawn is missed (<see cref="ForceTargets.Missed" />): it counts toward the targets and
///         tags its spawn has but can never be destroyed, and <see cref="Ongoing" /> lists it, so the area is never safe
///         and the contract ends only through withdrawal or its time limit. A vehicle whose setup fails after it spawned is
///         removed, so no enemy is left on the map that the force doesn't track.
///     </para>
/// </remarks>
internal sealed partial class ForceDirector
{
    private sealed partial class Field
    {
        private readonly Dictionary<AiVehicle, Transform> _goals = new();
        private readonly List<string> _missed = [];

        // The copies whose variants failed to spawn, for Ongoing.
        public IReadOnlyList<string> Missed => _missed;

        // The faction the force fields units of.
        private Faction? Target => ContractRules.Content?.Faction(contract.TargetId);

        private double VehicleDamage => Target?.VehicleDamage ?? Faction.DefaultVehicleDamage;

        // Spawns the variant near at as an enemy vehicle with a goal at its spot; null, with an error, when it can't.
        private GameObject? SpawnVariant(string id, Vector2 at)
        {
            if (UnitVariants.Current.Find(id) is not { } variant)
            {
                _logger.Error($"Force '{Force.Id}': variant '{id}' isn't available; it isn't spawned");
                return null;
            }

            AiVehicle vehicle;
            try
            {
                vehicle = EnemyVehicles.Spawn(variant, AiVehicles.FreeSpotNear(at, GroundSpots.Walkable), VehicleDamage,
                    Target?.FightingDistanceOf(variant.Id) ?? FightingDistance.Default);
            }
            catch (Exception e)
            {
                _logger.Error($"Force '{Force.Id}': could not spawn variant '{id}'", e);
                return null;
            }

            GameObject? goal = null;
            try
            {
                goal = new GameObject($"MercHavoc force goal {vehicle.name}");
                goal.transform.position = vehicle.Position;
                vehicle.Leader = goal.transform;
                vehicle.Command(AiOrder.Engage);
                _goals[vehicle] = goal.transform;
                return vehicle.gameObject;
            }
            catch (Exception e)
            {
                _logger.Error($"Force '{Force.Id}': could not give variant '{id}' its orders; it is removed", e);
                _goals.Remove(vehicle);
                if (goal != null)
                    Object.Destroy(goal);
                Object.Destroy(vehicle.gameObject);
                return null;
            }
        }

        // Counts the copy's variants that failed to spawn, by their places among the spawn's groups: they keep its targets and
        // tags from completing.
        private void Miss(ForceCopy copy, IReadOnlyCollection<int> places)
        {
            Targets.Missed(copy.Spawn, places.Select(p => copy.Spawn.GroupTags?[p]).ToList());
            var line = $"force squad '{copy.Spawn.Squad}' #{copy.Id}: {places.Count} variant unit(s) failed to spawn";
            _missed.Add(line);
            _logger.Error($"Force '{Force.Id}': {line}; the objectives counting them can't be completed");
        }

        // The prefab a unit of the force spawns: its unit group's, or a variant's chassis's; null when it has none.
        private GameObject? Prefab(string unit)
        {
            if (ForceUnit.Variant(unit) is not { } id)
                return _data.TryGetValue(unit, out var data) ? data.Prefab : null;
            return UnitVariants.Current.Find(id) is { } variant && EnemyVehicles.CanSpawn(variant) ? EnemyVehicles.Chassis(variant).ItemPrefab : null;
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
            foreach (var vehicle in Vehicles(copy))
                if (_goals.TryGetValue(vehicle, out var goal) && goal != null)
                    goal.position = target + Random.insideUnitCircle * spread;
        }

        // Removes the goals of vehicles that are gone, destroyed or stood down.
        private void CheckGoals()
        {
            foreach (var vehicle in _goals.Keys.Where(v => v == null || !EnemyUnits.Fighting(v)).ToList())
            {
                if (_goals[vehicle] != null)
                    Object.Destroy(_goals[vehicle].gameObject);
                _goals.Remove(vehicle);
            }
        }

        // Removes every goal and post, when the force stops being fielded.
        public void DropGoals()
        {
            foreach (var goal in _goals.Values.Where(g => g != null))
                Object.Destroy(goal.gameObject);
            _goals.Clear();
            DropPosts();
            DropHolds();
        }
    }
}
