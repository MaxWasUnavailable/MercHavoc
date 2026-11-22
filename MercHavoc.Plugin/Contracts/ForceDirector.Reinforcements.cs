using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI;
using Units.ComponentSystem;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The force's reinforcements, <see cref="ForceOrder.Hunt" /> steering and wave-area markers.
/// </summary>
/// <remarks>
///     <para>
///         Once the start is fielded, a <see cref="ForceSchedule" /> is fed a <see cref="MissionSnapshot" /> four times a
///         second, while the mission is played: the contract's objectives by <see cref="MissionObjective.State" />, the
///         objective group from <see cref="MissionHandler._objGroupIndex" /> (the contract's own groups, which
///         <see cref="MissionOverride" /> wrote onto the mission), the extraction open while
///         <see cref="MissionHandler._exitObject" /> is active (also while a group's temporary extraction runs), the
///         player's unit (<see cref="PlayerUnit" />) and its <see cref="HealthHandler" />, every living enemy
///         unit (<see cref="EnemyUnits" />), the force's units (escaped convoy units not counted as destroyed) and the
///         deployed squadmates. Triggers on
///         an objective group the contract doesn't have are dropped with a warning. Each reinforcement due fields its
///         copies like <see cref="Spawn" /> and shows its notice (<see cref="HudNotices" />).
///     </para>
///     <para>
///         <see cref="ForceOrder.Hunt" /> groups get their units' target (<see cref="Unit.SetTargetPosition" />) set near
///         the player's unit every few seconds, over the defend point their sector gives them. A copy spawned in a wave
///         area switches the area's map and radar markers on (<see cref="WaveSpawnArea._marker" />,
///         <see cref="WaveSpawnArea._radarMarker" />) as the game's waves do, and off again once the area isn't spawning.
///     </para>
/// </remarks>
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._objGroupIndex))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._active))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._missionData))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxHealth))]
[RequiresMember(typeof(Unit), nameof(Unit.SetTargetPosition))]
[RequiresMember(typeof(Unit), nameof(Unit._unitPosition))]
[RequiresMember(typeof(WaveSpawnArea), nameof(WaveSpawnArea._marker))]
[RequiresMember(typeof(WaveSpawnArea), nameof(WaveSpawnArea._radarMarker))]
[RequiresMember(typeof(WaveSpawnArea), nameof(WaveSpawnArea.IsSpawning))]
internal sealed partial class ForceDirector
{
    // Seconds between schedule ticks.
    private const float TickInterval = 0.25f;

    // Seconds between hunt orders, and how far from the player's unit hunting units are sent.
    private const float HuntInterval = 2f;
    private const float HuntSpread = 25f;

    // Seconds a wave area's markers stay on after a copy spawned there.
    private const float MarkerSeconds = 20f;

    private sealed partial class Field
    {
        private readonly Dictionary<WaveSpawnArea, float> _markers = new();
        private IReadOnlyList<ContractObjective> _objectives = [];
        private ForceSchedule? _schedule;
        private int _fieldedUnits;
        private float _nextTick;
        private float _nextHunt;

        // The units fielded so far: start, respawns and reinforcements, counted as they spawn.
        public int FieldedUnits => _fieldedUnits;

        // The schedule's reinforcements that can still bring in enemies, for Ongoing.
        public IEnumerable<string> ArmedReinforcements() =>
            _schedule == null
                ? []
                : _schedule.Pending.Select(p => p.Reinforcement).Concat(_schedule.Waiting)
                    .Select(r => $"force reinforcement '{r.Spawn.Squad}' ({Describe(r.When)})");

        private void StartSchedule(Contract contract)
        {
            _objectives = contract.Objectives;
            var handler = ContractRun.Handler();
            var groups = handler == null || handler._missionData == null ? 0 : handler._missionData.ObjectiveGroups?.Count ?? 0;
            _schedule = new ForceSchedule(Force.Reinforcements, groups, Cap, SpawnUnits);
            foreach (var dropped in _schedule.Dropped)
                _logger.Warn($"Force '{Force.Id}': reinforcement '{dropped.Spawn.Squad}' waits for {Describe(dropped.When)}, " +
                             $"but the contract has {groups} objective group(s); it never spawns");
        }

        public void Reinforce()
        {
            var now = Time.time;
            if (now >= _nextTick)
            {
                _nextTick = now + TickInterval;
                Tick();
            }

            if (now >= _nextHunt)
            {
                _nextHunt = now + HuntInterval;
                Hunt();
                Assault();
                HoldPosts();
            }

            Steer(now);
            HideMarkers(now);
        }

        private void Tick()
        {
            if (_schedule == null)
                return;
            var snapshot = Snapshot();
            LogCompletions(snapshot.Objectives);
            var tick = _schedule.Tick(snapshot);
            foreach (var held in tick.NewlyHeld)
                LogHeld($"reinforcement '{held.Spawn.Squad}'", SpawnUnits(held.Spawn));
            foreach (var fired in tick.Fired)
                _logger.Info($"Force '{Force.Id}': reinforcement '{fired.Spawn.Squad}' fired on {Describe(fired.When)}" +
                             (fired.DelaySeconds > 0 ? $", spawning in {fired.DelaySeconds:0.#}s" : ""));
            foreach (var due in tick.Due)
            {
                var groups = Roster.Field(due.Spawn).Sum(SpawnCopy);
                _logger.Info($"Force '{Force.Id}': reinforcement '{due.Spawn.Squad}' fielded {groups} group(s)");
                if (groups > 0 && due.Notice != null)
                    HudNotices.Show(due.Notice);
            }
        }

        private MissionSnapshot Snapshot()
        {
            var handler = ContractRun.Handler();
            var player = PlayerUnit.Position();
            var exit = handler == null ? null : handler._exitObject;
            var open = exit != null && exit.activeInHierarchy;
            var bridge = Object.FindAnyObjectByType<PlayerHealthHandler>();
            var health = bridge == null ? null : bridge.GetComponent<HealthHandler>();
            var squadmates = SquadDeployment.Deployed.Select(d => d.Ally).ToList();
            return new MissionSnapshot
            {
                Time = Time.timeSinceLevelLoad,
                Objectives = Objectives(),
                Group = handler != null && handler._active ? handler._objGroupIndex + 1 : 0,
                ExtractionAvailable = open,
                ExtractionDistance = open && player is { } position ? Vector2.Distance(position, exit!.transform.position) : null,
                Enemies = EnemyUnits.Living().Count(),
                ForceLiving = Living(),
                ForceFielded = _fieldedUnits,
                ForceDestroyed = _fieldedUnits - Units().Count - _escaped,
                HealthPercent = health == null || health._maxHealth <= 0 ? null : health._currentHealth * 100.0 / health._maxHealth,
                SquadmatesLost = squadmates.Count(a => a.IsDestroyed),
                SquadmatesAlive = squadmates.Count(a => !a.IsDestroyed && !a.IsStoodDown)
            };
        }

        // The contract's objectives found in the scene: failed if any of an id's objectives failed, completed once all are.
        private List<ObjectiveStatus> Objectives()
        {
            var scene = ContractRun.Objectives().GroupBy(o => o.MissionObjectiveData.name).ToDictionary(g => g.Key, g => g.Select(o => o.State).ToList());
            return _objectives.Where(o => scene.ContainsKey(o.Id)).Select(o => new ObjectiveStatus(o.Id, o.Required, Progress(scene[o.Id]))).ToList();
        }

        private static ObjectiveProgress Progress(IReadOnlyList<MissionObjective.ObjectiveState> states)
        {
            if (states.Contains(MissionObjective.ObjectiveState.failed))
                return ObjectiveProgress.Failed;
            if (states.All(s => s == MissionObjective.ObjectiveState.completed))
                return ObjectiveProgress.Completed;
            return states.Contains(MissionObjective.ObjectiveState.active) ? ObjectiveProgress.Active : ObjectiveProgress.Inactive;
        }

        // Counts a spawned copy's units and switches the markers of the wave area it entered at, if any, on.
        private void CopySpawned(IReadOnlyList<GameObject> groups, WaveSpawnArea? area)
        {
            _fieldedUnits += groups.Sum(g => EnemyUnits.In(g).Count());
            if (PlayerUnit.Position() is { } player)
            {
                var at = (Vector2)groups[0].transform.position;
                var sites = ProtectTarget.StandingSites().Select(s => Vector2.Distance(s, at)).DefaultIfEmpty(float.NaN).Min();
                _logger.Info($"Force '{Force.Id}': groups spawned {Vector2.Distance(at, player):0} units from the player's unit" +
                             (float.IsNaN(sites) ? "" : $", {sites:0} from the nearest protect site"));
            }
            if (area == null)
                return;
            if (area._marker != null)
                area._marker.Enabled = true;
            if (area._radarMarker != null)
                area._radarMarker.gameObject.SetActive(true);
            _markers[area] = Time.time + MarkerSeconds;
        }

        private void HideMarkers(float now)
        {
            if (_markers.Count == 0)
                return;
            foreach (var area in _markers.Where(m => m.Value <= now).Select(m => m.Key).ToList())
            {
                if (area != null && area.IsSpawning)
                    continue;
                _markers.Remove(area!);
                if (area == null)
                    continue;
                if (area._marker != null)
                    area._marker.Enabled = false;
                if (area._radarMarker != null)
                    area._radarMarker.gameObject.SetActive(false);
            }
        }

        // Sends the units of the hunting copies' living groups, and of the escorts once their convoy is gone, to points
        // around the player's unit; the vehicles of reinforcing copies too, which no sector moves.
        private void Hunt()
        {
            if (PlayerUnit.Position() is not { } target)
                return;
            foreach (var copy in Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Hunt || c.Spawn.Order == ForceOrder.Escort && ConvoyGone))
            {
                foreach (var group in _groups.TryGetValue(copy.Id, out var groups) ? groups.Where(Alive) : [])
                foreach (var unit in group.GetComponentsInChildren<Unit>().Where(u => u._unitPosition != null))
                    unit.SetTargetPosition(target + Random.insideUnitCircle * HuntSpread);
                SteerVehicles(copy, target, HuntSpread);
            }

            foreach (var copy in Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Reinforce))
                SteerVehicles(copy, target, HuntSpread);
        }

        // The spawns held for room under the cap, and the living units against it.
        private string HeldStatus()
        {
            var held = Roster.Held.Count + (_schedule?.Held.Count ?? 0);
            return $"Living cap: {(held > 0 ? $"held: {held} spawn(s), " : "")}living {Living()}/{Cap.Max}";
        }

        private IEnumerable<string> ScheduleStatus()
        {
            if (_schedule == null)
                return [];
            var player = PlayerUnit.Position();
            var exit = ContractRun.Handler() is { } handler && handler != null ? handler._exitObject : null;
            var extraction = exit == null || !exit.activeInHierarchy ? "closed"
                : player is not { } position ? "open"
                : $"open at {(Vector2)exit.transform.position - position:0} from the player's unit";
            var lines = new List<string> { $"Reinforcements: armed {_schedule.Armed}, force units fielded {_fieldedUnits}, extraction {extraction}" };
            lines.AddRange(_schedule.Pending.Select(p => p.Held
                ? $"  reinforcement '{p.Reinforcement.Spawn.Squad}' is held for room"
                : $"  reinforcement '{p.Reinforcement.Spawn.Squad}' spawns at {p.At:0}s"));
            lines.AddRange(_schedule.Waiting.Select(r => $"  reinforcement '{r.Spawn.Squad}' waits for {Describe(r.When)}"));
            if (player is { } unit)
                lines.AddRange(Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Hunt && _groups.ContainsKey(c.Id)).Select(c =>
                    $"  #{c.Id} '{c.Spawn.Squad}' hunting: {Distance(c, unit):0} from the player's unit"));
            var sites = ProtectTarget.StandingSites().ToList();
            lines.AddRange(Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Assault && _groups.ContainsKey(c.Id)).Select(c =>
                sites.Count > 0
                    ? $"  #{c.Id} '{c.Spawn.Squad}' assaulting: {sites.Min(s => Distance(c, s)):0} from the nearest protect site"
                    : $"  #{c.Id} '{c.Spawn.Squad}' assaulting: no protect site standing; hunting"));
            return lines;
        }

        // The distance from the copy's nearest unit or vehicle to the position. A unit moves as the object of its
        // UnitPosition, below the object carrying its Unit and CoreComponent.
        private float Distance(ForceCopy copy, Vector2 position) =>
            _groups[copy.Id].Where(Alive).SelectMany(g => g.GetComponentsInChildren<Unit>()).Where(u => u._unitPosition != null)
                .Select(u => (Vector2)u._unitPosition.transform.position)
                .Concat(Vehicles(copy).Select(v => v.Position))
                .Select(p => Vector2.Distance(p, position))
                .DefaultIfEmpty(float.NaN).Min();

        private static string Describe(ForceTrigger when) =>
            when.Kind switch
            {
                ForceTriggerKind.ExtractionAvailable or ForceTriggerKind.SquadmateLost => when.Kind.ToString(),
                ForceTriggerKind.ObjectiveCompleted or ForceTriggerKind.ObjectiveFailed => $"{when.Kind} {when.Objective}",
                _ => $"{when.Kind} {when.Value:0.#}"
            };
    }
}
