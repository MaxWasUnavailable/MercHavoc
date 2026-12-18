using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Gives a contract that escorts units to the extraction a walk of some length, and one that escorts a column the ends of
///     its route. The mission's spawns (<see cref="MissionPlayerSpawner.SetSpawns" />, run as the mission activates) are set
///     with the extraction at one of the map's exit points at least <see cref="EscortWalk.LeastWalk" /> from the spawn point
///     the game picks, else at the farthest (<see cref="EscortWalk.Exit" />); for a column, with the squad at the spawn point
///     nearest an end of the map's escort path and the extraction at the exit point nearest its other end
///     (<see cref="EscortColumn.Ends" />).
/// </summary>
[Feature(SquadStart.FeatureName)]
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner._exitObject))]
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner._exitPoints))]
internal static class EscortExit
{
    /// <summary>True when the running contract fields escorted units bound for the extraction or driving as a column.</summary>
    public static bool Applies =>
        ContractRun.Contract is { } contract &&
        contract.Objectives.Any(o => o.Spec?.Escort is { Of: null } terms && (terms.Column || terms.Destination.Kind == ForcePlacementKind.NearExtraction));

    private static bool Column => ContractRun.Contract is { } contract && contract.Objectives.Any(o => o.Spec?.Escort is { Of: null, Column: true });

    /// <summary>
    ///     Sets the mission's spawns with the extraction away from the player's unit, or at the ends of a column's route; false,
    ///     with nothing done, when the spawner has no spawn or exit points, so the game's own runs.
    /// </summary>
    public static bool SetSpawns(MissionPlayerSpawner spawner)
    {
        if (spawner._spawner == null || spawner._spawnPoints is not { Length: > 0 } || spawner._exitObject == null)
            return false;
        var exits = (spawner._exitPoints ?? []).Where(e => e != null).ToList();
        if (exits.Count == 0)
            return false;
        var drops = spawner._spawnPoints.Where(p => p != null).ToList();
        var exitPlaces = exits.Select(e => ScenePlaces.ToVector(e.position)).ToList();

        Transform point;
        int index;
        if (Column && EscortColumn.Ends(EscortPaths.All(), drops.Select(d => ScenePlaces.ToVector(d.position)).ToList(), exitPlaces) is { } ends)
        {
            point = drops[ends.Drop];
            index = ends.Exit;
        }
        else
        {
            point = spawner._spawnPoints[Random.Range(0, spawner._spawnPoints.Length)];
            index = EscortWalk.Exit(ScenePlaces.ToVector(point.position), exitPlaces, Random.value);
        }

        spawner._exitObject.transform.position = exits[index].position;
        MercHavocPlugin.Log.Info($"The extraction is {Vector2.Distance(point.position, exits[index].position):0} units from the squad's drop " +
                                 $"(exit point {index + 1} of {exits.Count})");
        spawner._spawner.SpawnPlayerAtPoint(point);
        return true;
    }
}
