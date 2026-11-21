using System;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.GameMode;
using Pathfinding;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Brings the squad down beside the sites it defends. In a contract with a required protect objective, the mission's
///     spawns (<see cref="MissionPlayerSpawner.SetSpawns" />, run as the mission activates) are set in another order: the
///     extraction is placed first, then the protect objectives' sites are set up ahead of the player's unit
///     (<see cref="ProtectTarget.PlaceAhead" />, as if it stood at the spawn point the game picks), and the player's unit,
///     with the squadmates around it, spawns on the first walkable, clear spot of <see cref="SiteDrop" /> around the
///     required ones' sites. Without such a spot it spawns at the game's spawn point.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner._spawner))]
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner._spawnPoints))]
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner.PlaceExit))]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.SpawnPlayerAtPoint))]
internal static class SquadStart
{
    /// <summary>The self-check feature of the squad's start beside the defended sites.</summary>
    public const string FeatureName = "Squad start at the sites";

    // The colliders a spot must have clear around it (Default, the player's side, the enemy side), and how far.
    private const int BlockingLayers = 577;
    private const float SpotClearance = 6f;
    private const float WalkableTolerance = 1f;

    /// <summary>True when the running contract defends sites: it has a required protect objective.</summary>
    public static bool Applies =>
        MercMode.State.IsActive && ContractRun.Contract is { } contract && Features.IsEnabled(typeof(ProtectTarget)) &&
        contract.Objectives.Any(o => o.Required && o.Spec?.Protect != null);

    /// <summary>
    ///     Sets the mission's spawns for a contract that defends sites; false, with nothing done, when the spawner has
    ///     nothing to spawn the player's unit with, so the game's own runs.
    /// </summary>
    public static bool SetSpawns(MissionPlayerSpawner spawner)
    {
        if (spawner._spawner == null || spawner._spawnPoints == null || spawner._spawnPoints.Length == 0)
            return false;

        var point = spawner._spawnPoints[Random.Range(0, spawner._spawnPoints.Length)];
        spawner.PlaceExit();
        Vector2? drop = null;
        try
        {
            drop = Drop(point.position);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not pick the squad's drop beside the defended sites; it drops at the game's spawn point", e);
        }

        if (drop is not { } spot)
        {
            spawner._spawner.SpawnPlayerAtPoint(point);
            return true;
        }

        // The spawner reads the point only while it spawns the unit, which it does at once.
        var marker = new GameObject("MercHavoc squad drop point").transform;
        marker.SetPositionAndRotation(spot, point.rotation);
        try
        {
            spawner._spawner.SpawnPlayerAtPoint(marker);
        }
        finally
        {
            Object.Destroy(marker.gameObject);
        }

        return true;
    }

    // The spot beside the defended sites the squad drops on, or null to drop at the game's spawn point.
    private static Vector2? Drop(Vector2 spawnPoint)
    {
        var sites = ProtectTarget.PlaceAhead(spawnPoint);
        if (sites.Count == 0)
        {
            MercHavocPlugin.Log.Warn("The defended sites could not be set up ahead of the squad; it drops at the game's spawn point");
            return null;
        }

        foreach (var candidate in SiteDrop.Candidates(sites.Select(ScenePlaces.ToVector).ToList(), Random.value))
        {
            var spot = new Vector2(candidate.X, candidate.Y);
            if (!Usable(spot))
                continue;
            var centre = sites.Aggregate(Vector2.zero, (sum, s) => sum + s) / sites.Count;
            MercHavocPlugin.Log.Info($"The squad drops at ({spot.x:0}, {spot.y:0}), {Vector2.Distance(spot, centre):0} units from the defended sites' centre " +
                                     $"instead of the spawn point {Vector2.Distance(spawnPoint, centre):0} units from it");
            return spot;
        }

        MercHavocPlugin.Log.Warn("No clear spot beside the defended sites; the squad drops at the game's spawn point");
        return null;
    }

    // Walkable ground on the scene's A* graph with no collider of either side or the map close by.
    private static bool Usable(Vector2 spot)
    {
        if (AstarPath.active != null)
        {
            var nearest = AstarPath.active.GetNearest(spot, NearestNodeConstraint.Walkable);
            if (nearest.node == null || Vector2.Distance(nearest.position, spot) > WalkableTolerance)
                return false;
        }

        return Physics2D.OverlapCircle(spot, SpotClearance, BlockingLayers) == null;
    }
}
