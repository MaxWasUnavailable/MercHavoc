using System;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using AI.Units;
using MercHavoc.Allies;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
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
///         second, while the mission is played (<see cref="MissionWatch" />), with the force's units (escaped convoy units
///         not counted as destroyed) and whether one was in combat (<see cref="UnitBrain.CheckActiveCombat" />,
///         <see cref="AiVehicle.IsEngaged" />). Triggers on
///         an objective group the contract doesn't have are dropped with a warning. Each reinforcement due fields its
///         copies like <see cref="Spawn" />, shows its notice (<see cref="HudNotices" />) and raises
///         <see cref="Reinforced" />.
///     </para>
///     <para>
///         <see cref="ForceOrder.Hunt" /> groups get their units' target (<see cref="Unit.SetTargetPosition" />) set near
///         the player's unit every few seconds, over the defend point their sector gives them, except while escorted units
///         stranded at a work objective wait for the player's unit (<see cref="EscortGroup.AnyWaiting" />): then they hold
///         a post where they are (<see cref="HuntAim" />, <c>HoldWhileWaiting</c>), as a duel's squad does at first. A copy spawned in a wave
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
[RequiresMember(typeof(UnitBrain), nameof(UnitBrain.CheckActiveCombat))]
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

    /// <summary>Raised with a reinforcement's squad or squad pattern (<see cref="ForceSpawn.Squad" />) once it is fielded or coming down.</summary>
    public static event Action<string>? Reinforced;

    private sealed partial class Field
    {
        private readonly Dictionary<WaveSpawnArea, float> _markers = new();
        private ForceSchedule? _schedule;
        private int _fieldedUnits;
        private bool _contact;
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

        private void StartSchedule()
        {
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
                Shell(now);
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
            var failed = new List<ForceSpawn>();
            foreach (var due in tick.Due)
            {
                var groups = Roster.Field(due.Spawn).Sum(SpawnCopy);
                _logger.Info($"Force '{Force.Id}': reinforcement '{due.Spawn.Squad}' fielded {groups} group(s)");
                if (groups == 0)
                {
                    failed.Add(due.Spawn);
                    continue;
                }

                if (due.Notice != null)
                    HudNotices.Show(due.Notice);
                Reinforced?.Invoke(due.Spawn.Squad);
            }

            foreach (var spawn in failed)
                GiveUp(spawn);
        }

        // Fails the destroy objectives counting a spawn that fielded nothing when none of their units was fielded and none
        // can come any more.
        private void GiveUp(ForceSpawn spawn)
        {
            foreach (var tag in spawn.Tags.Concat(spawn.Target ? new string?[] { null } : []).Where(t => Targets.Tally(t).Fielded == 0 && !Coming(t)).ToList())
            {
                Targets.GiveUp(tag);
                _logger.Warn($"Force '{Force.Id}': none of its {(tag == null ? "targets" : $"'{tag}' units")} was fielded and none can be; their destroy objectives fail");
            }
        }

        public MissionSnapshot Snapshot() => MissionWatch.Snapshot(contract) with
        {
            ForceLiving = Living(),
            AlliesLiving = AllyGroup.Living,
            ForceFielded = _fieldedUnits,
            ForceDestroyed = _fieldedUnits - Units().Count - _escaped,
            Contact = _contact = _contact || InCombat()
        };

        // Whether a unit of the force is in combat, looked for only when a reinforcement waits for it. A vehicle's own brains
        // are its point defences', whose targets aren't units.
        private bool InCombat()
        {
            if (Force.Reinforcements.All(r => r.When.Kind != ForceTriggerKind.Contact))
                return false;
            var groups = _groups.Values.SelectMany(g => g).Where(Alive).ToList();
            return groups.SelectMany(g => g.GetComponentsInChildren<UnitBrain>())
                       .Any(b => b.GetComponentInParent<AiVehicle>() == null && b.CheckActiveCombat()) ||
                   groups.SelectMany(g => g.GetComponentsInChildren<AiVehicle>()).Any(v => v.IsEngaged);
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

        // Sends the units of the hunting copies' living groups, and the escorts that left their columns, to points around the
        // player's unit; the vehicles of reinforcing copies too, which no sector moves. None while stranded units wait, or
        // during the head start a hidden start gives (the hidden start part).
        private void Hunt()
        {
            var waiting = EscortGroup.AnyWaiting || Time.time < _huntFrom;
            if (!waiting)
                ReleaseHolds();
            var player = PlayerUnit.Position() is { } p ? ScenePlaces.ToVector(p) : (System.Numerics.Vector2?)null;
            var aim = HuntAim.Target(waiting, player);
            foreach (var copy in Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Hunt))
            {
                var units = UnitsOf(copy);
                if (aim is not { } point)
                {
                    if (waiting && Lead(copy, units) is { } lead)
                        HoldWhileWaiting(copy, lead);
                    continue;
                }

                var at = new Vector2(point.X, point.Y);
                foreach (var unit in units)
                    unit.SetTargetPosition(at + Random.insideUnitCircle * HuntSpread);
                SteerVehicles(copy, at, HuntSpread);
            }

            if (aim is not { } aimed)
                return;
            var target = new Vector2(aimed.X, aimed.Y);

            foreach (var escort in _convoys.Values.SelectMany(c => c.Escorts).Where(e => e.Living && e.Released))
                escort.SendTo(target + Random.insideUnitCircle * HuntSpread);
            foreach (var copy in Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Reinforce))
                SteerVehicles(copy, target, HuntSpread);
        }

        // The spawns held for room under the cap, and the living units against it.
        private string HeldStatus()
        {
            var held = Roster.Held.Count + (_schedule?.Held.Count ?? 0);
            return $"Living cap: {(held > 0 ? $"held: {held} spawn(s), " : "")}living {LivingOfCap()}";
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
            var waiting = EscortGroup.AnyWaiting;
            if (player is { } unit)
                lines.AddRange(Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Hunt && _groups.ContainsKey(c.Id)).Select(c =>
                    $"  #{c.Id} '{c.Spawn.Squad}' hunting: {(waiting ? "holding while stranded units wait; " : "")}{Distance(c, unit):0} from the player's unit"));
            var sites = ProtectTarget.AssaultedSites().ToList();
            lines.AddRange(Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Assault && _groups.ContainsKey(c.Id)).Select(c =>
                sites.Count > 0
                    ? $"  #{c.Id} '{c.Spawn.Squad}' assaulting: {sites.Min(s => Distance(c, s)):0} from the nearest protect site"
                    : waiting
                        ? $"  #{c.Id} '{c.Spawn.Squad}' assaulting: no protect site standing; holding while stranded units wait"
                        : $"  #{c.Id} '{c.Spawn.Squad}' assaulting: no protect site standing; hunting"));
            return lines;
        }

        // ", 120 from the nearest escorted unit" while escorted units are on their way; empty otherwise.
        private string EscortedDistance(ForceCopy copy)
        {
            var escorted = EscortGroup.Standing().ToList();
            return escorted.Count == 0 || !_groups.ContainsKey(copy.Id) ? "" : $", {escorted.Min(e => Distance(copy, e)):0} from the nearest escorted unit";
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
                ForceTriggerKind.ExtractionAvailable or ForceTriggerKind.SquadmateLost or ForceTriggerKind.Contact => when.Kind.ToString(),
                ForceTriggerKind.ObjectiveCompleted or ForceTriggerKind.ObjectiveFailed or ForceTriggerKind.ObjectiveTaken => $"{when.Kind} {when.Objective}",
                _ => $"{when.Kind} {when.Value:0.#}"
            };
    }
}
