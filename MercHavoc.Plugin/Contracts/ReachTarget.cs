using System;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Numerics = System.Numerics;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of a reach objective: measures the distance from the player's unit (<see cref="PlayerUnit" />) to
///     the objective's place. The place is the objective's objects, which are the target's <c>Target</c> from the start
///     (so the game gives it a HUD indicator) and hidden until placed: once the objective is active and the player's unit
///     is in the scene (or after <see cref="PlayerWait" /> seconds), it is picked from the candidates of its placement
///     (<see cref="ObjectivePlaces" />) and marked on the tac map, radar and HUD.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(AICommand), nameof(AICommand._sectors))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector._sectorDefendPoints))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._exitObject))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
internal sealed class ReachTarget : ContractTarget
{
    // Seconds of mission time to wait for the player's unit before the place is picked without it.
    private const float PlayerWait = 15f;

    private bool _placed;

    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        Target = objects;
    }

    /// <inheritdoc />
    protected override ObjectiveInput? Input()
    {
        var player = PlayerUnit.Position();
        if (!_placed && !Place(player))
            return null;
        return new ObjectiveInput(Time.deltaTime, player is { } position ? Vector2.Distance(position, Objects.transform.position) : null);
    }

    private bool Place(Vector2? player)
    {
        if (player == null && Time.timeSinceLevelLoad < PlayerWait)
        {
            Objects.SetActive(false);
            return false;
        }

        var placement = Objective.Spec!.Place ?? ForcePlacement.Sectors;
        var candidates = Candidates(placement);
        if (candidates.Count == 0 && placement.Kind != ForcePlacementKind.Sectors)
        {
            MercHavocPlugin.Log.Warn($"Objective '{Objective.Id}': {Describe(placement)} not found; picking a sector's defend point");
            candidates = Candidates(ForcePlacement.Sectors);
        }

        if (candidates.Count == 0)
        {
            MercHavocPlugin.Log.Warn($"Objective '{Objective.Id}': the map has no place for it; it is placed at the player's unit");
            candidates = [player is { } at ? (Vector3)at : transform.position];
        }

        var index = ObjectivePlaces.Pick(candidates.Select(c => ToVector(c)).ToList(), player is { } from ? ToVector(from) : null, Seed);
        var place = candidates[index];
        Objects.transform.position = place;
        Objects.SetActive(true);
        _placed = true;
        MercHavocPlugin.Log.Info($"Objective '{Objective.Id}' placed at {Describe(placement)} ({place.x:0}, {place.y:0})" +
                                 (player is { } unit ? $", {Vector2.Distance(unit, place):0} units from the player's unit" : ""));
        return true;
    }

    // The positions a placement offers in the loaded scene.
    private static List<Vector3> Candidates(ForcePlacement placement)
    {
        var command = Object.FindAnyObjectByType<AICommand>();
        var sectors = command == null ? [] : command._sectors.Where(s => s != null).ToList();
        switch (placement.Kind)
        {
            case ForcePlacementKind.Sector:
                return sectors.Where(s => string.Equals(s.name, placement.Target, StringComparison.OrdinalIgnoreCase)).SelectMany(DefendPoints).ToList();
            case ForcePlacementKind.WaveArea:
                return Object.FindObjectsByType<WaveSpawnArea>(FindObjectsSortMode.None).Select(a => a.transform.position).ToList();
            case ForcePlacementKind.NearObjective:
                return ObjectivePosition(placement.Target) is { } objective ? [objective] : [];
            case ForcePlacementKind.NearExtraction:
                var handler = ContractRun.Handler();
                return handler == null || handler._exitObject == null ? [] : [handler._exitObject.transform.position];
            default:
                return sectors.SelectMany(DefendPoints).ToList();
        }
    }

    // A sector's defend points, or the sector's own position when it has none.
    private static IEnumerable<Vector3> DefendPoints(AICommandSector sector)
    {
        var points = (sector._sectorDefendPoints ?? []).Where(p => p != null).Select(p => p.transform.position).ToList();
        return points.Count > 0 ? points : [sector.transform.position];
    }

    // An objective's position: its first target's target, else its first object, else its own.
    private static Vector3? ObjectivePosition(string? id)
    {
        var objective = ContractRun.Objectives().FirstOrDefault(o => o.MissionObjectiveData.name == id);
        if (objective == null)
            return null;
        var target = (objective.Targets ?? []).Where(t => t != null).Select(t => t.Target).FirstOrDefault(t => t != null);
        var shown = (objective._objectiveObjects ?? []).FirstOrDefault(o => o != null);
        return target != null ? target.transform.position : shown != null ? shown.transform.position : objective.transform.position;
    }

    private static string Describe(ForcePlacement placement) => placement.Kind switch
    {
        ForcePlacementKind.Sector => $"sector '{placement.Target}'",
        ForcePlacementKind.WaveArea => "a wave area",
        ForcePlacementKind.NearObjective => $"objective '{placement.Target}'",
        ForcePlacementKind.NearExtraction => "the extraction",
        _ => "a sector's defend point"
    };

    private static Numerics.Vector2 ToVector(Vector2 position) => new(position.x, position.y);
}
