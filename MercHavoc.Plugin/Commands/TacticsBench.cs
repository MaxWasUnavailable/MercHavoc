using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gunnery;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Tactics;
using MercHavoc.Common.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>A series of fights: who fights whom, where, for how long and how often, and the levels of tactics that take turns.</summary>
internal sealed record TacticsRun(IReadOnlyList<Variant> Squad, string Foes, int Count, Vector2 At, float Distance, float Seconds, int Passes, IReadOnlyList<int> Levels, GunnerySkill? Gunnery);

/// <summary>
///     Measures how a squad fights with each level of tactics (0 for none), one fight after the other: the squad stands beside the
///     player's unit, which can't be hurt and doesn't fire, and attacks foes that attack it. Per fight it takes how long it lasts, until a side is
///     destroyed or the time is up, the time to the first kill (all the time a fight may take without one), the kills, the damage dealt and lost, the changes of target per member and minute,
///     the mean distance from the target and the part of the time a member fires from outside 60 degrees of the way its target
///     faces, and reports each level's mean with its error.
/// </summary>
internal sealed class TacticsBench : MonoBehaviour
{
    private const float Front = 60f;
    private const float Spacing = 10f;
    private const float FoeDamage = 0.14f;
    private const float FoeDistance = 36f;
    private const float Pause = 1.5f;

    private static readonly string[] Measures = ["fight s", "first kill s","kills", "dealt", "lost", "members lost", "switches/min", "distance", "off its front"];
    private static TacticsBench? _instance;

    private readonly Dictionary<int, List<float[]>> _fights = [];
    private readonly List<AiVehicle> _squad = [];
    private readonly List<Foe> _foes = [];
    private readonly Dictionary<AiVehicle, Component> _targets = [];
    private TacticsRun _run = null!;
    private int _fight = -1;
    private float _startedAt;
    private float _nextAt;
    private float? _firstKill;
    private float _engaged;
    private float _distance;
    private float _offFront;
    private int _switches;
    private int _frames;
    private float _time;

    private bool Done => _fight >= _run.Passes * _run.Levels.Count;

    public static void Begin(TacticsRun run)
    {
        Stop();
        _instance = new GameObject("MercHavoc tactics bench") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<TacticsBench>();
        _instance._run = run;
    }

    public static void Stop()
    {
        if (_instance == null)
            return;
        _instance.Clear();
        Destroy(_instance.gameObject);
        _instance = null;
    }

    public static string Report() => _instance == null ? "No bench running" : _instance.Describe();

    private void Update()
    {
        if (Done || PlayerUnit.Body() is not { } player)
            return;
        player.position = _run.At;
        player.linearVelocity = Vector2.zero;
        if (Time.time < _nextAt)
            return;
        if (_squad.Count == 0)
        {
            if (++_fight < _run.Passes * _run.Levels.Count)
                Spawn(player);
            return;
        }

        _frames++;
        _time += Time.unscaledDeltaTime;
        Watch();
        var time = Time.time - _startedAt;
        if (time < _run.Seconds && _foes.Any(foe => !foe.IsDown) && _squad.Any(member => !member.IsDestroyed))
            return;
        var most = Mathf.Max(_engaged, 0.01f);
        var level = _run.Levels[_fight % _run.Levels.Count];
        if (!_fights.TryGetValue(level, out var fights))
            _fights[level] = fights = [];
        fights.Add([time, _firstKill ?? _run.Seconds, _foes.Count(foe => foe.IsDown), _foes.Sum(foe => foe.Lost), _squad.Sum(Lost), _squad.Count(member => member.IsDestroyed),
            _switches * 60f / most, _distance / most, _offFront / most]);
        Clear();
        _nextAt = Time.time + Pause;
    }

    private void Spawn(Rigidbody2D player)
    {
        var level = _run.Levels[_fight % _run.Levels.Count];
        foreach (var health in player.transform.root.GetComponentsInChildren<HealthHandler>())
            health.ToggleInvulnerable(true);
        for (var i = 0; i < _run.Count; i++)
            _foes.AddRange(Foe.Spawn(_run.Foes, _run.At + new Vector2(Beside(i, _run.Count), _run.Distance)));
        for (var i = 0; i < _run.Squad.Count; i++)
        {
            var variant = _run.Squad[i];
            var loadout = UnitLoadouts.Build(UnitVehicles.For(variant, EnemyVehicles.Chassis(variant)), variant.Loadout, GameItems.Load().All);
            var member = AiVehicles.Spawn(loadout, AiVehicles.FreeSpotNear(_run.At + new Vector2(Beside(i, _run.Squad.Count), -Spacing)), UnitSide.Player, player.transform, $"bench member {i}");
            member.Gunnery = _run.Gunnery;
            member.Tactics = level == 0 ? null : (TacticsLevel)level;
            member.Command(AiOrder.Engage);
            _squad.Add(member);
        }

        _startedAt = Time.time;
        _firstKill = null;
        _engaged = _distance = _offFront = 0f;
        _switches = 0;
    }

    private void Watch()
    {
        foreach (var foe in _foes)
            foe.Look();
        if (_firstKill == null && _foes.Any(foe => foe.IsDown))
            _firstKill = Time.time - _startedAt;
        foreach (var member in _squad)
        {
            if (!member.IsEngaged || member.EngageTarget is not { } target)
                continue;
            var opponent = Tactician.OpponentOf(target);
            // A change of target counts only while the one before is still in the fight.
            if (_targets.TryGetValue(member, out var before) && before != opponent && _foes.Any(foe => foe.Has(before) && !foe.IsDown))
                _switches++;
            _targets[member] = opponent;
            var from = member.Position - (Vector2)target.bounds.center;
            _engaged += Time.deltaTime;
            _distance += from.magnitude * Time.deltaTime;
            if (Vector2.Angle(from, Tactician.FacingOf(target)) > Front)
                _offFront += Time.deltaTime;
        }
    }

    private void Clear()
    {
        foreach (var member in _squad.Where(member => member != null))
            Destroy(member.gameObject);
        foreach (var foe in _foes)
            foe.Remove();
        _squad.Clear();
        _foes.Clear();
        _targets.Clear();
    }

    private string Describe()
    {
        var report = new StringBuilder(FormattableString.Invariant(
            $"{string.Join(",", _run.Squad.Select(variant => variant.Id))} against {_run.Count} {_run.Foes}: fight {Mathf.Max(_fight, 0)} of {_run.Passes * _run.Levels.Count}, {_time / Mathf.Max(_frames, 1) * 1000f:0.0} ms a frame, done {Done}"));
        foreach (var (level, fights) in _fights.OrderBy(entry => entry.Key))
            report.Append($"\n{level} ({fights.Count}): ").Append(string.Join(", ", Measures.Select((measure, i) => $"{measure} {Mean(fights.Select(fight => fight[i]).ToList())}")));
        return report.ToString();
    }

    private static string Mean(IReadOnlyList<float> values)
    {
        var mean = values.Average();
        var error = values.Count < 2 ? 0f : Mathf.Sqrt(values.Sum(value => (value - mean) * (value - mean)) / (values.Count - 1) / values.Count);
        return FormattableString.Invariant($"{mean:0.##}±{error:0.##}");
    }

    private static float Beside(int index, int count) => Spacing * (index - (count - 1) / 2f);

    private static float Lost(AiVehicle vehicle)
    {
        var status = vehicle.Status;
        return status.MaxHealth + status.MaxArmor + status.MaxShield - status.Health - status.Armor - status.Shield;
    }

    // A unit the squad fights: a vehicle, or one of a HIVE group.
    private sealed class Foe
    {
        private const string HiveOption = "hive:";

        private readonly GameObject _root;
        private readonly AiVehicle? _vehicle;
        private readonly CoreComponent? _core;
        private readonly List<UnitComponent> _parts;

        private Foe(GameObject root)
        {
            _root = root;
            _vehicle = root.GetComponent<AiVehicle>();
            _core = root.GetComponentInChildren<CoreComponent>(true);
            _parts = root.GetComponentsInChildren<UnitComponent>(true).ToList();
        }

        public bool IsDown { get; private set; }

        public float Lost { get; private set; }

        public static IEnumerable<Foe> Spawn(string foes, Vector2 at)
        {
            if (!foes.StartsWith(HiveOption, StringComparison.OrdinalIgnoreCase))
            {
                var vehicle = EnemyVehicles.Spawn(UnitVariants.Current.Find(foes) ?? throw new CommandException($"No variant '{foes}'"), at, FoeDamage, FoeDistance);
                vehicle.Command(AiOrder.Engage);
                return [new Foe(vehicle.gameObject)];
            }

            var group = foes.Substring(HiveOption.Length);
            if (!ForceDirector.LoadedGroups().TryGetValue(group, out var data) || data.Prefab == null)
                throw new CommandException($"No unit group '{group}' is loaded");
            var spawned = Instantiate(data.Prefab, at, Quaternion.Euler(0f, 0f, -90f));
            return spawned.GetComponentsInChildren<CoreComponent>(true).Select(core => new Foe(core.gameObject)).ToList();
        }

        public bool Has(Component opponent) => opponent != null && _root != null && opponent.transform.IsChildOf(_root.transform);

        public void Look()
        {
            if (IsDown)
                return;
            if (_vehicle != null)
            {
                Lost = TacticsBench.Lost(_vehicle);
                IsDown = _vehicle.IsDestroyed;
                return;
            }

            IsDown = _root == null || !_root.activeInHierarchy || _core == null || _core._essentialComponents.All(part => part == null || part._currentStructureHealth <= 0f);
            Lost = _parts.Where(part => part != null).Sum(part => part._structureHealth - part._currentStructureHealth + part._armorValue - part._currentArmorValue);
        }

        public void Remove()
        {
            if (_root != null)
                Destroy(_vehicle == null && _root.transform.parent != null ? _root.transform.root.gameObject : _root);
        }
    }
}
