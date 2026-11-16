using System.Collections.Generic;
using System.Linq;
using DataManager;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>Describes the game's missions and the loaded mission scene, for authoring contract templates.</summary>
internal static class MissionSurvey
{
    /// <summary>Every mission with its map, difficulty, enemy type and objective groups.</summary>
    public static string Missions()
    {
        var manager = Object.FindAnyObjectByType<MissionDataManager>();
        if (manager == null)
            return "The game's managers are not loaded yet";

        var lines = new List<string>();
        foreach (var mission in manager._missionData.Missions.Where(m => m != null))
        {
            lines.Add($"{mission.name} | '{mission.MissionName}' | scene {(mission.MapData == null ? "?" : mission.MapData.MissionScene)} | " +
                      $"map '{(mission.MapData == null ? "?" : mission.MapData.MapName)}' | difficulty {mission.MissionDifficulty} | " +
                      $"spawn x{mission.SpawnModifier} points x{mission.PointLimitModifier} | enemies {Name(mission.EnemyTypeData)}" +
                      $" ({(mission.EnemyTypeData == null || mission.EnemyTypeData.EnemyTypeProperty == null ? "?" : mission.EnemyTypeData.EnemyTypeProperty.name)}) | " +
                      $"hive {Name(mission.MissionHIVEType)} | status {mission.MissionStatus} | reward {Name(mission.Reward)}");
            var groups = mission.ObjectiveGroups ?? [];
            for (var i = 0; i < groups.Count; i++)
                lines.Add($"  group {i}{(groups[i].AllowTemporaryExtraction ? " (temporary extraction)" : "")}: " +
                          string.Join("; ", (groups[i].Objectives ?? []).Select(Describe)));
        }

        lines.Add("Enemy types: " + string.Join("; ", Resources.FindObjectsOfTypeAll<EnemyTypeData>()
            .Select(e => $"{e.name} ({(e.EnemyTypeProperty == null ? "?" : e.EnemyTypeProperty.name)}, " +
                         $"{e.UnitGroupSpawnLists?.Length ?? 0} spawn lists, {e.UnitGroupWaveSpawnLists?.Length ?? 0} wave lists)")));
        return string.Join("\n", lines);
    }

    /// <summary>The loaded scene's mission handlers and their objectives with target kinds and failure wiring.</summary>
    public static string Scene()
    {
        var lines = new List<string>();
        foreach (var handler in Object.FindObjectsByType<MissionHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            lines.Add($"handler '{handler.name}' for {Name(handler._missionData)} active={handler._active}");
            foreach (var objective in handler._objectives.Where(o => o != null))
            {
                var targets = (objective.Targets ?? []).Where(t => t != null).Select(t => t.GetType().Name).Distinct();
                lines.Add($"  {Describe(objective.MissionObjectiveData)} state {objective.State} | targets {string.Join(",", targets)} | " +
                          $"on failed: {Listeners(objective.OnFailed)} | on completion: {Listeners(objective.OnCompletion)}");
            }
        }

        return lines.Count == 0 ? "No mission handler in the scene" : string.Join("\n", lines);
    }

    private static string Describe(MissionObjectiveData? data) =>
        data == null ? "null" : $"{data.name} [{data.ObjectiveType}, {(data.ObjectiveTypeData == null ? "?" : data.ObjectiveTypeData.Name)}]";

    private static string Listeners(UnityEventBase unityEvent)
    {
        var count = unityEvent.GetPersistentEventCount();
        return count == 0
            ? "none"
            : string.Join(",", Enumerable.Range(0, count).Select(i =>
            {
                var target = unityEvent.GetPersistentTarget(i);
                return $"{(target == null ? "?" : target.GetType().Name)}.{unityEvent.GetPersistentMethodName(i)}";
            }));
    }

    private static string Name(Object? asset) => asset == null ? "none" : asset.name;
}
