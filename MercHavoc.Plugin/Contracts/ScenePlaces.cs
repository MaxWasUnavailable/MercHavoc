using System;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Numerics = System.Numerics;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The places of the objectives the game mode adds in the loaded mission scene: the candidates of a placement in the
///     force placement grammar, which <see cref="ObjectivePlaces" /> picks from.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(AICommand), nameof(AICommand._sectors))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector._sectorDefendPoints))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._exitObject))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
internal static class ScenePlaces
{
    /// <summary>
    ///     The positions <paramref name="placement" /> offers objective <paramref name="objectiveId" /> in the loaded scene,
    ///     and how the placement reads in the log. A placement with no candidate falls back to the sectors' defend points,
    ///     with a warning; empty when the scene has none of those either.
    /// </summary>
    public static (List<Vector3> Places, string Where) Candidates(string objectiveId, ForcePlacement placement)
    {
        var candidates = Candidates(placement);
        if (candidates.Count > 0 || placement.Kind == ForcePlacementKind.Sectors)
            return (candidates, Describe(placement));
        MercHavocPlugin.Log.Warn($"Objective '{objectiveId}': {Describe(placement)} not found; picking a sector's defend point");
        return (Candidates(ForcePlacement.Sectors), Describe(ForcePlacement.Sectors));
    }

    /// <summary>The Core vector of a scene position.</summary>
    public static Numerics.Vector2 ToVector(Vector2 position) => new(position.x, position.y);

    /// <summary>Warns when the places of objective <paramref name="objectiveId" /> overlap each other or those <paramref name="taken" /> by others.</summary>
    public static void WarnOfCrowding(string objectiveId, IReadOnlyList<Numerics.Vector2> places, IReadOnlyCollection<Numerics.Vector2> taken)
    {
        if (!ObjectivePlaces.AreSpaced(places, taken))
            MercHavocPlugin.Log.Warn($"Objective '{objectiveId}': the map has no room to keep its {places.Count} places apart");
    }

    private static string Describe(ForcePlacement placement) => placement.Kind switch
    {
        ForcePlacementKind.Sector => $"sector '{placement.Target}'",
        ForcePlacementKind.WaveArea => "a wave area",
        ForcePlacementKind.NearObjective => $"objective '{placement.Target}'",
        ForcePlacementKind.NearExtraction => "the extraction",
        ForcePlacementKind.Site => "the site",
        ForcePlacementKind.Points => "the contract's point",
        ForcePlacementKind.Point => $"point '{placement.Target}'",
        _ => "a sector's defend point"
    };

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
                return ObjectivePositions(placement.Target);
            case ForcePlacementKind.NearExtraction:
                var handler = ContractRun.Handler();
                return handler == null || handler._exitObject == null ? [] : [handler._exitObject.transform.position];
            case ForcePlacementKind.Site:
                return ContractRun.Site is { } site ? [site] : [];
            case ForcePlacementKind.Points or ForcePlacementKind.Point:
                return ContractRun.Point(placement) is { } point ? [point] : [];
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

    // An objective's positions: each of the sites left of a protect objective, else its first target's target, else its
    // first object, else its own.
    private static List<Vector3> ObjectivePositions(string? id)
    {
        var objective = ContractRun.Objectives().FirstOrDefault(o => o.MissionObjectiveData.name == id);
        if (objective == null)
            return [];
        var sites = (objective.Targets ?? []).OfType<ProtectTarget>().Where(t => t != null).SelectMany(t => t.Standing()).Select(p => (Vector3)p).ToList();
        if (sites.Count > 0)
            return sites;
        var target = (objective.Targets ?? []).Where(t => t != null).Select(t => t.Target).FirstOrDefault(t => t != null);
        var shown = (objective._objectiveObjects ?? []).FirstOrDefault(o => o != null);
        return [target != null ? target.transform.position : shown != null ? shown.transform.position : objective.transform.position];
    }
}
