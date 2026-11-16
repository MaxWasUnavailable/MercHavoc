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
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Removes the enemy units a contract's mission map places itself, in an initial pass over its scene before anything
///     spawns, so a contract's enemies are the ones spawned for it (the map's sectors and waves, which field the
///     contract's target faction, or the contract's force) and the objective targets of its own objectives
///     (<see cref="MapClearance" />). <see cref="List" /> and <see cref="Remove(IEnumerable{EnemyUnit})" /> serve the
///     debug command.
/// </summary>
/// <remarks>
///     <para>
///         The pass runs on <see cref="SceneManager.sceneLoaded" /> for the contract's mission scene, which Unity raises
///         once the scene's objects have run <c>Awake</c> and <c>OnEnable</c> and before their first <c>Start</c>. Nothing
///         has spawned by then: the <see cref="AICommand" /> fills its sectors in <c>Start</c> (<c>InitSectors</c>, then
///         <see cref="AICommandSector.InitSector" />), a <see cref="RandomEnemySpawner" /> spawns in <c>Start</c> or
///         <c>Update</c>, an <see cref="E_Spawner" /> in <c>Update</c>, the waves and the contract's force once the mission
///         is played. Every living enemy unit (<see cref="EnemyUnits" />) at that moment was placed by the map. The pass
///         takes the active ones and the inactive ones that the contract's handler activates in its <c>Start</c>: every
///         object on their path that is inactive itself is one of its <see cref="MissionHandler._missionObjects" />. An
///         inactive unit deactivated sees no <c>OnDisable</c>. Units inactive in their own right, which scene events
///         activate later (<see cref="MissionHandler.OnActivateMission" />, an objective's <c>OnEnableObjective</c> or
///         <c>OnCompletion</c>, triggers), stay. Each left unit is logged.
///     </para>
///     <para>
///         In <c>MissionObjective.Awake</c> the objectives select their targets and deactivate their objective objects,
///         leaving the selected targets active; the contract's handler activates the first objective group's objective
///         objects in its <c>Start</c>. A contract objective's target objects are its <see cref="MissionObjective.Targets" />
///         and <see cref="ObjectiveTarget" /> children with each one's <see cref="ObjectiveTarget.Target" />, and its
///         <see cref="MissionObjective._objectiveObjects" />; their units stay, active or not, with a warning for each
///         selected one when the contract's target faction isn't the map's own. The other missions' active handlers
///         deactivate their <see cref="MissionHandler._missionObjects" /> in their <c>Start</c>, after the pass, so the
///         units in them are left to that. An objective that isn't active activates its selected targets' objects every
///         frame (<c>EnableObjectiveObjects(false)</c> in <c>Update</c>), so an object carrying an
///         <see cref="ObjectiveTarget" /> is never deactivated: the units under it go one by one, and a unit carrying one
///         is left.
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
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._missionData))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._missionObjects))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._selectedObjectiveTargets))]
[RequiresMember(typeof(EliminationScoringHandler), nameof(EliminationScoringHandler._callOnDisable))]
[RequiresMember(typeof(OnDisableAudioPlayer), nameof(OnDisableAudioPlayer._disableClip))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._coreName))]
internal static class MapEnemies
{
    /// <summary>The self-check feature of the map's enemy removal.</summary>
    public const string FeatureName = "Map enemy removal";

    private static ILogger _logger = null!;
    private static string _last = "none";

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(MapEnemies)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; the enemy units contract maps place themselves stay");
            return;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        DebugState.Register("map-enemies-removed", () => _last);
    }

    /// <summary>
    ///     The active enemy units of the loaded mission, each with what it is: force, objective target, left (another
    ///     mission's or carrying an objective target), from the map's spawners, or an enemy-side vehicle.
    /// </summary>
    public static IReadOnlyList<string> List()
    {
        var (clearance, objects) = Classify();
        var force = ForceDirector.Units().Select(u => u.Id).ToHashSet();
        IEnumerable<string> Lines(IEnumerable<MapUnit> units, string what) => units.Where(u => u.Active).Select(unit =>
        {
            var core = objects[unit.Id].GetComponent<CoreComponent>();
            return $"{Describe(unit, objects)} at {Position(objects[unit.Id].transform.position)}: {(force.Contains(core.GetInstanceID()) ? "force" : what)}";
        });
        var vehicles = EnemyUnits.LivingVehicles().Select(EnemyUnit.Of).Select(unit =>
            $"{unit.Name} ({unit.GameObject!.name}) at {Position(unit.Position)}: {(force.Contains(unit.Id) ? "force" : "enemy vehicle")}");

        return Lines(clearance.Removed, "map spawner")
            .Concat(Lines(clearance.Targets, "objective target"))
            .Concat(Lines(clearance.Left, "left"))
            .Concat(vehicles)
            .ToList();
    }

    /// <summary>
    ///     Takes <paramref name="units" /> off the map without their death, for testing and for escaping convoy units
    ///     (<see cref="ForceDirector" />): a core is deactivated, a vehicle
    ///     destroyed. Returns their names.
    /// </summary>
    public static IReadOnlyList<string> Remove(IEnumerable<EnemyUnit> units)
    {
        var removed = units.ToList();
        var names = removed.Select(u => u.Name).ToList();
        foreach (var unit in removed)
        {
            if (unit.Core != null)
                Remove(unit.Core.gameObject);
            else if (unit.Vehicle != null)
                Object.Destroy(unit.Vehicle.gameObject);
        }

        return names;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !MercMode.State.IsActive || !ContractRun.IsLoading(scene) || ContractRun.Contract is not { } contract)
            return;

        try
        {
            if (ContractRun.Handler() == null)
            {
                _logger.Warn($"Contract '{contract.Name}': the scene has no handler for its mission; the map's enemy units stay");
                return;
            }

            Clear(contract);
        }
        catch (Exception e)
        {
            _logger.Error("Could not remove the map's enemy units", e);
        }
    }

    private static void Clear(Contract contract)
    {
        var (clearance, objects) = Classify();
        foreach (var unit in clearance.Removed)
            _logger.Info($"Contract '{contract.Name}': removed the map's enemy unit {Describe(unit, objects)}{(unit.Active ? "" : " (inactive)")} " +
                         $"at {Position(objects[unit.Id].transform.position)}");
        foreach (var unit in clearance.Left)
            _logger.Info($"Contract '{contract.Name}': left the enemy unit {Describe(unit, objects)} at {Position(objects[unit.Id].transform.position)}, " +
                         (objects[unit.Id].GetComponent<ObjectiveTarget>() == null ? "in another mission's objects" : "carrying an objective target"));
        // The map's own units belong to its native faction; the contract fields an enemy type only for another one.
        if (contract.Enemies.EnemyType != null)
            foreach (var unit in clearance.SelectedTargets)
                _logger.Warn($"Contract '{contract.Name}': objective target {Describe(unit, objects)} belongs to the map's own faction, not {contract.TargetName}; it stays");
        foreach (var id in clearance.RemovalRoots)
            Remove(objects[id]);

        var removed = clearance.Removed.Count == 0 ? "" : $" ({string.Join(", ", clearance.Removed.Select(u => objects[u.Id].GetComponent<CoreComponent>()._coreName))})";
        _last = $"{clearance.Removed.Count} removed{removed}; {clearance.Targets.Count} objective target(s), {clearance.Left.Count} left";
        _logger.Info($"Contract '{contract.Name}': removed {clearance.Removed.Count} of the map's enemy unit(s) before spawning; " +
                     $"kept {clearance.Targets.Count} objective target(s); left {clearance.Left.Count} (other missions', carrying an objective target)");
    }

    // The clearance of the living enemy units, active or not, with the objects of the units and their groups by instance id.
    private static (MapClearance Clearance, Dictionary<int, GameObject> Objects) Classify()
    {
        var objects = new Dictionary<int, GameObject>();
        int Id(GameObject o)
        {
            var id = o.GetInstanceID();
            objects[id] = o;
            return id;
        }

        var units = EnemyUnits.LivingCores(inactive: true).Select(c =>
        {
            var group = c.GetComponentInParent<UnitGroup>(true);
            return new MapUnit(Id(c.gameObject), group == null ? null : Id(group.gameObject), Path(c.transform), InactiveSelf(c.transform));
        }).ToList();
        return (MapClearance.Of(units, SceneObjects()), objects);
    }

    private static string Describe(MapUnit unit, IReadOnlyDictionary<int, GameObject> objects)
    {
        var core = objects[unit.Id].GetComponent<CoreComponent>();
        var group = unit.Group is { } id ? $" in {objects[id].name}" : "";
        return $"{core._coreName} ({core.name}{group})";
    }

    private static string Position(Vector2 position) => $"({position.x:0}, {position.y:0})";

    private static MapObjects SceneObjects()
    {
        var handler = ContractRun.Handler();
        var own = Ids(handler == null ? [] : handler._missionObjects);
        var others = Object.FindObjectsByType<MissionHandler>(FindObjectsSortMode.None)
            .Where(h => h != handler && h.isActiveAndEnabled)
            .SelectMany(h => Ids(h._missionObjects))
            .Where(id => !own.Contains(id))
            .ToHashSet();
        var carriers = Object.FindObjectsByType<ObjectiveTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Select(t => t.gameObject.GetInstanceID())
            .ToHashSet();

        var ids = ContractRun.Contract?.Objectives.Select(o => o.Id).ToHashSet() ?? [];
        var objectives = ContractRun.Objectives().Where(o => ids.Contains(o.MissionObjectiveData.name)).ToList();
        var targets = objectives.SelectMany(TargetObjects).Where(o => o != null).Distinct().Select(o => Path(o.transform)).ToList();
        var unselected = objectives.SelectMany(o => Targets(o).Where(t => !(o._selectedObjectiveTargets ?? []).Contains(t)))
            .SelectMany(t => new[] { t.gameObject, t.Target })
            .Where(o => o != null)
            .Select(o => o.GetInstanceID())
            .ToHashSet();
        return new MapObjects(targets, own, others, carriers, unselected);
    }

    private static HashSet<int> Ids(IEnumerable<GameObject>? objects) =>
        (objects ?? []).Where(o => o != null).Select(o => o.GetInstanceID()).ToHashSet();

    private static List<ObjectiveTarget> Targets(MissionObjective objective) =>
        (objective.Targets ?? []).Concat(objective.GetComponentsInChildren<ObjectiveTarget>(true)).Where(t => t != null).Distinct().ToList();

    private static IEnumerable<GameObject> TargetObjects(MissionObjective objective)
    {
        var targets = Targets(objective);
        return new[] { objective.gameObject }
            .Concat(targets.Select(t => t.gameObject))
            .Concat(targets.Select(t => t.Target))
            .Concat(objective._objectiveObjects ?? []);
    }

    // The objects from the transform up that are inactive themselves.
    private static IReadOnlyList<int> InactiveSelf(Transform transform)
    {
        var inactive = new List<int>();
        for (var t = transform; t != null; t = t.parent)
            if (!t.gameObject.activeSelf)
                inactive.Add(t.gameObject.GetInstanceID());
        return inactive;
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
