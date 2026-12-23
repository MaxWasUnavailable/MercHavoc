using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using DataManager;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>Describes the game's missions and the loaded mission scene, for authoring contract templates.</summary>
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner._spawnPoints))]
[RequiresMember(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner._exitPoints))]
[RequiresMember(typeof(AICommand), nameof(AICommand._sectors))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector._sectorSpawnPoints))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector._sectorDefendPoints))]
[RequiresMember(typeof(WaveSpawnArea), nameof(WaveSpawnArea._spawnPoints))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._exitObject))]
internal static class MissionSurvey
{
    /// <summary>
    ///     The loaded scene's places with their distances to the running contract's standing protect sites (their centre)
    ///     and to the player's unit: the player's spawn and exit points, the extraction, the sectors' spawn and defend
    ///     points and the wave areas' spawn points, each marked when it is in sight of the player's unit, cut
    ///     off from it or no ground a unit fits on.
    /// </summary>
    public static string Places()
    {
        var sites = ProtectTarget.StandingSites().ToList();
        Vector2? centre = sites.Count == 0 ? null : sites.Aggregate(Vector2.zero, (sum, s) => sum + s) / sites.Count;
        var player = PlayerUnit.Position();

        string At(Vector2 at) =>
            $"({at.x:0}, {at.y:0}" + (centre is { } c ? $", sites {Vector2.Distance(at, c):0}" : "") +
            (player is { } p ? $", player {Vector2.Distance(at, p):0}{(SightLines.Open(at, p) ? " in sight" : "")}{(GroundSpots.Joined(at, p) ? "" : " cut off")}" : "") +
            $"{(GroundSpots.Refusal(at, 5f) is { } refused ? $", {refused}" : "")})";

        string List(IEnumerable<Component?>? points) =>
            string.Join(" ", (points ?? []).Where(p => p != null).Select(p => At(p!.transform.position)));

        var lines = new List<string>
        {
            $"sites: {(sites.Count == 0 ? "none" : string.Join(" ", sites.Select(At)))}",
            $"player's unit: {(player is { } unit ? At(unit) : "none")}"
        };
        foreach (var spawner in Object.FindObjectsByType<MissionPlayerSpawner>(FindObjectsSortMode.None))
            lines.Add($"'{spawner.name}': player spawn points {List(spawner._spawnPoints)}; exit points {List(spawner._exitPoints)}");
        var handler = ContractRun.Handler();
        if (handler != null && handler._exitObject != null)
            lines.Add($"extraction: {At(handler._exitObject.transform.position)}");
        var command = Object.FindAnyObjectByType<AICommand>();
        foreach (var sector in command == null ? [] : command._sectors.Where(s => s != null))
            lines.Add($"sector '{sector.name}': spawn {List(sector._sectorSpawnPoints)}; defend {List(sector._sectorDefendPoints)}");
        foreach (var area in Object.FindObjectsByType<WaveSpawnArea>(FindObjectsSortMode.None))
            lines.Add($"wave area '{area.name}': spawn {List(area._spawnPoints)}");
        return string.Join("\n", lines);
    }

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

    /// <summary>The loaded objective types with what their marks on the tac map, the radar and in the field look like.</summary>
    public static string ObjectiveTypes() => string.Join("\n", Resources.FindObjectsOfTypeAll<ObjectiveTypeData>().OrderBy(t => t.name).Select(t =>
        $"{t.name} '{t.Name}' | map {Name(t.Texture)} {Hex(t.Color)} | field {Name(t.IndicatorSprite)} {Hex(t.IndicatorColor)} | radar " +
        (t.RadarMarkerData == null ? "none" : $"{t.RadarMarkerData.name}: {Name(t.RadarMarkerData.MarkerSprite)} {Hex(t.RadarMarkerData.MarkerColor)} " +
                                              $"size {t.RadarMarkerData.Size}{(t.RadarMarkerData.AlwaysDisplay ? ", always shown" : "")}")));

    private static string Hex(Color color) => $"#{ColorUtility.ToHtmlStringRGBA(color)}";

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
