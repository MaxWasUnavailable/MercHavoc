using System;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.GameMode;
using Units.ComponentSystem;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Checks a contract's mission for enemy units pre-placed on the map as its scene is loaded
///     (<see cref="SceneLoadManager.OnSelectedMissionSceneLoaded" />) and logs a warning for each: the enemies of a
///     contract are meant to be the ones spawned for it (the map's sectors and waves, which field the contract's target
///     faction, or the contract's force) and the objective targets of its own objectives (<see cref="MapEnemySurvey" />).
///     Nothing is removed; <see cref="Remove(IEnumerable{CoreComponent})" /> and <see cref="RemovePreplaced" /> take units
///     off the map for testing.
/// </summary>
/// <remarks>
///     <para>
///         The event comes once the scene's objects have started: the <see cref="AICommand" /> has filled its sectors,
///         and the contract's <see cref="MissionHandler" /> has activated its first objective group and its mission
///         objects, while the other missions' handlers have deactivated theirs. The pre-placed units are then the living
///         enemy units (<see cref="EnemyUnits" />) that aren't objective targets and weren't spawned through
///         <see cref="SectorSpawnPoint.Spawn" />, which <see cref="Patches.SectorSpawnPointPatch" /> records in the loaded
///         scene: the map's sectors and waves and the contract's force spawning at spawn points. Units instantiated any
///         other way aren't recorded and count as pre-placed once they are alive: an <see cref="E_Spawner" />'s or a
///         <see cref="RandomEnemySpawner" />'s, and the force's copies entering by drop pod (<c>ForceDirector.Pods</c>);
///         <see cref="List" /> names the force's units as such. A contract objective's target objects are the
///         <see cref="MissionObjective" /> itself, its <see cref="MissionObjective.Targets" /> with each one's
///         <see cref="ObjectiveTarget.Target" />, and its <see cref="MissionObjective._objectiveObjects" />.
///     </para>
///     <para>
///         A removed unit (or its whole group) is deactivated, as the game's own death deactivates a unit's root, but
///         without the death: no <see cref="CoreComponent.OnDeath" /> or <see cref="CoreComponent.OnCoreDestroyed" />, so
///         no kill feed or salvage. <see cref="EliminationScoringHandler" /> scores on <c>OnDisable</c>, which counts toward
///         elimination objectives and the <see cref="AICommand" />'s threat level, so its <c>_callOnDisable</c> is switched
///         off first, as is the <see cref="OnDisableAudioPlayer" /> sound.
///     </para>
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnSelectedMissionSceneLoaded))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._missionData))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
[RequiresMember(typeof(EliminationScoringHandler), nameof(EliminationScoringHandler._callOnDisable))]
[RequiresMember(typeof(OnDisableAudioPlayer), nameof(OnDisableAudioPlayer._disableClip))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._coreName))]
internal static class PreplacedEnemies
{
    /// <summary>The self-check feature of the pre-placed enemy check.</summary>
    public const string FeatureName = "Pre-placed enemy check";

    private static readonly HashSet<GameObject> Spawned = [];
    private static ILogger _logger = null!;
    private static string _last = "none";

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(PreplacedEnemies)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; contract missions aren't checked for pre-placed enemies");
            return;
        }

        SceneManager.sceneLoaded += (_, mode) =>
        {
            if (mode == LoadSceneMode.Single)
                Spawned.Clear();
        };
        SceneLoadManager.OnSelectedMissionSceneLoaded += OnMissionLoaded;
        DebugState.Register("map-enemies-preplaced", () => _last);
    }

    /// <summary>Records an object spawned through <see cref="SectorSpawnPoint.Spawn" /> in a contract's mission.</summary>
    public static void RecordSpawn(GameObject spawned) => Spawned.Add(spawned);

    /// <summary>The living enemy units of the loaded contract mission, each with what it is: force, spawned, objective target or pre-placed.</summary>
    public static IReadOnlyList<string> List()
    {
        var (survey, objects) = Survey();
        var force = ForceDirector.Units().ToHashSet();
        string Line(MapUnit unit, string what)
        {
            var core = objects[unit.Id].GetComponent<CoreComponent>();
            return $"{Describe(unit, objects)}: {(force.Contains(core) ? "force" : what)}";
        }

        return survey.Spawned.Select(u => Line(u, "spawned"))
            .Concat(survey.Targets.Select(u => Line(u, "objective target")))
            .Concat(survey.Preplaced.Select(u => Line(u, "pre-placed")))
            .ToList();
    }

    /// <summary>Takes <paramref name="units" /> off the map without their death, for testing; returns their names.</summary>
    public static IReadOnlyList<string> Remove(IEnumerable<CoreComponent> units)
    {
        var removed = units.ToList();
        foreach (var unit in removed)
            Remove(unit.gameObject);
        return removed.Select(u => u._coreName).ToList();
    }

    /// <summary>
    ///     Takes the loaded contract mission's pre-placed units off the map without their death (a group whose units are
    ///     all pre-placed as a whole), for testing; returns their names.
    /// </summary>
    public static IReadOnlyList<string> RemovePreplaced()
    {
        var (survey, objects) = Survey();
        var names = survey.Preplaced.Select(u => objects[u.Id].GetComponent<CoreComponent>()._coreName).ToList();
        foreach (var id in survey.RemovalRoots)
            Remove(objects[id]);
        return names;
    }

    private static void OnMissionLoaded(MissionData mission)
    {
        if (!MercMode.State.IsActive || ContractRun.Contract is not { } contract)
            return;

        try
        {
            var handler = ContractRun.Handler();
            if (handler == null || handler._missionData != mission)
                return;

            var (survey, objects) = Survey();
            foreach (var unit in survey.Preplaced)
                _logger.Warn($"Contract '{contract.Name}': pre-placed enemy unit {Describe(unit, objects)} at {Position(objects[unit.Id])}");

            _last = $"{survey.Preplaced.Count} pre-placed, {survey.Targets.Count} objective target(s), {survey.Spawned.Count} spawned at load";
            _logger.Info($"Contract '{contract.Name}': {survey.Preplaced.Count} pre-placed enemy unit(s) at load; " +
                         $"{survey.Targets.Count} objective target(s) and {survey.Spawned.Count} spawned");
        }
        catch (Exception e)
        {
            _logger.Error("Could not check the mission for pre-placed enemies", e);
        }
    }

    // The survey of the living enemy units, with the objects of the units and their groups by instance id.
    private static (MapEnemySurvey Survey, Dictionary<int, GameObject> Objects) Survey()
    {
        var objects = new Dictionary<int, GameObject>();
        int Id(GameObject o)
        {
            var id = o.GetInstanceID();
            objects[id] = o;
            return id;
        }

        var units = EnemyUnits.Living().Select(c =>
        {
            var group = c.GetComponentInParent<UnitGroup>();
            return new MapUnit(Id(c.gameObject), group == null ? null : Id(group.gameObject), Path(c.transform));
        }).ToList();
        var spawned = Spawned.Where(o => o != null).Select(o => o.GetInstanceID()).ToHashSet();
        return (MapEnemySurvey.Of(units, spawned, TargetPaths().ToList()), objects);
    }

    private static string Describe(MapUnit unit, IReadOnlyDictionary<int, GameObject> objects)
    {
        var core = objects[unit.Id].GetComponent<CoreComponent>();
        var group = unit.Group is { } id ? $" in {objects[id].name}" : "";
        return $"{core._coreName} ({core.name}{group})";
    }

    private static string Position(GameObject unit) => $"({unit.transform.position.x:0}, {unit.transform.position.y:0})";

    // The target objects of the running contract's own objectives, each with its ancestors.
    private static IEnumerable<IReadOnlyList<int>> TargetPaths()
    {
        var ids = ContractRun.Contract?.Objectives.Select(o => o.Id).ToHashSet() ?? [];
        var objectives = ContractRun.Objectives().Where(o => ids.Contains(o.MissionObjectiveData.name));
        return objectives.SelectMany(TargetObjects).Where(o => o != null).Distinct().Select(o => Path(o.transform));
    }

    private static IEnumerable<GameObject> TargetObjects(MissionObjective objective)
    {
        var targets = (objective.Targets ?? []).Concat(objective.GetComponentsInChildren<ObjectiveTarget>(true)).Where(t => t != null).ToList();
        return new[] { objective.gameObject }
            .Concat(targets.Select(t => t.gameObject))
            .Concat(targets.Select(t => t.Target))
            .Concat(objective._objectiveObjects ?? []);
    }

    private static IReadOnlyList<int> Path(Transform transform)
    {
        var path = new List<int>();
        for (var t = transform; t != null; t = t.parent)
            path.Add(t.gameObject.GetInstanceID());
        return path;
    }

    // Deactivates a unit or group as its death would, without scoring it or playing its disable sound.
    private static void Remove(GameObject root)
    {
        foreach (var scoring in root.GetComponentsInChildren<EliminationScoringHandler>(true))
            scoring._callOnDisable = false;
        foreach (var audio in root.GetComponentsInChildren<OnDisableAudioPlayer>(true))
            audio._disableClip = null;
        root.SetActive(false);
    }
}
