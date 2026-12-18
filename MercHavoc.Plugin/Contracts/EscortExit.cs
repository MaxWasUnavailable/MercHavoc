using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Gives a contract that escorts units to the extraction a walk of some length. The mission's spawns
///     (<see cref="MissionPlayerSpawner.SetSpawns" />, run as the mission activates) are set with the extraction at one of the
///     map's exit points at least <see cref="EscortWalk.LeastWalk" /> from the spawn point the game picks, else at the
///     farthest (<see cref="EscortWalk.Exit" />).
/// </summary>
[Feature(SquadStart.FeatureName)]
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner._exitObject))]
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner._exitPoints))]
internal static class EscortExit
{
    /// <summary>True when the running contract fields escorted units bound for the extraction.</summary>
    public static bool Applies =>
        ContractRun.Contract is { } contract &&
        contract.Objectives.Any(o => o.Spec?.Escort is { Of: null } terms && terms.Destination.Kind == ForcePlacementKind.NearExtraction);

    /// <summary>
    ///     Sets the mission's spawns with the extraction away from the player's unit; false, with nothing done, when the
    ///     spawner has no spawn or exit points, so the game's own runs.
    /// </summary>
    public static bool SetSpawns(MissionPlayerSpawner spawner)
    {
        if (spawner._spawner == null || spawner._spawnPoints is not { Length: > 0 } || spawner._exitObject == null)
            return false;
        var exits = (spawner._exitPoints ?? []).Where(e => e != null).ToList();
        if (exits.Count == 0)
            return false;

        var point = spawner._spawnPoints[Random.Range(0, spawner._spawnPoints.Length)];
        var drop = ScenePlaces.ToVector(point.position);
        var index = EscortWalk.Exit(drop, exits.Select(e => ScenePlaces.ToVector(e.position)).ToList(), Random.value);
        spawner._exitObject.transform.position = exits[index].position;
        MercHavocPlugin.Log.Info($"The extraction is {Vector2.Distance(point.position, exits[index].position):0} units from the squad's drop " +
                                 $"(exit point {index + 1} of {exits.Count})");
        spawner._spawner.SpawnPlayerAtPoint(point);
        return true;
    }
}
