using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Combat;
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

/// <summary>A level of tactics (0 for none) with a habit, or null for none, as the bench reports them under <paramref name="Name" />.</summary>
internal sealed record BenchPilot(string Name, int Level, DrivingHabit? Habit);

/// <summary>
///     A series of fights: who fights whom, where, for how long and how often, the pilots that take turns, the squad's order and
///     whether the foes are out of sight half of the time.
/// </summary>
internal sealed record TacticsRun(IReadOnlyList<Variant> Squad, IReadOnlyList<string> Foes, int Count, Vector2 At, float Distance, float Seconds, int Passes, IReadOnlyList<BenchPilot> Pilots,
    GunnerySkill? Gunnery, OrderKind Order, bool Hides);

/// <summary>
///     Measures how a squad fights with each level of tactics and habit, one fight after the other: the squad stands beside the
///     player's unit, which can't be hurt and doesn't fire but counts as firing at the foe furthest off, and is attacked by foes that
///     come a few seconds after it. Per fight it takes how long it lasts, until a side is
///     destroyed or the time is up, the time to the first kill (all the time a fight may take without one), the kills, the damage dealt and lost, the changes of target per member and minute,
///     the mean distance from the target, the part of the time a member fires from outside 60 degrees of the way its target
///     faces, the parts it fires on the player's target and on the toughest foe, the shots without a foe in sight, the furthest a member gets
///     from the place it holds (from the player on other orders), the time to the first shot and the part of the time before the foes come that a member's
///     first weapon points away from them. It reports each pilot's means with their errors.
/// </summary>
internal sealed class TacticsBench : MonoBehaviour
{
    private const float Front = 60f;
    private const float Spacing = 10f;
    private const float FoeDamage = 0.14f;
    private const float FoeDistance = 36f;
    private const float Pause = 1.5f;

    // How long the squad stands before the foes come, and how long hiding foes are in sight and out of it, in seconds.
    private const float Lead = 4f;
    private const float Hidden = 4f;

    private static readonly string[] Measures =
    [
        "fight s", "first kill s", "kills", "dealt", "lost", "members lost", "switches/min", "distance", "off its front",
        "on player's target", "on toughest", "shots unseen", "furthest", "first shot s", "aims back"
    ];

    private static TacticsBench? _instance;

    private readonly Dictionary<string, List<float[]>> _fights = [];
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
    private bool _foesCame;
    private float _onPlayers;
    private float _onToughest;
    private int _unseen;
    private int _shots;
    private float _furthest;
    private float? _firstShot;
    private float _idle;
    private float _back;

    private bool Done => _fight >= _run.Passes * _run.Pilots.Count;

    private BenchPilot Pilot => _run.Pilots[_fight % _run.Pilots.Count];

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
            if (++_fight < _run.Passes * _run.Pilots.Count)
                Spawn(player);
            return;
        }

        if (!_foesCame)
        {
            WatchIdle();
            if (Time.time >= _startedAt)
                SpawnFoes();
            return;
        }

        _frames++;
        _time += Time.unscaledDeltaTime;
        Watch();
        var time = Time.time - _startedAt;
        if (time < _run.Seconds && _foes.Any(foe => !foe.IsDown) && _squad.Any(member => !member.IsDestroyed))
            return;
        var most = Mathf.Max(_engaged, 0.01f);
        if (!_fights.TryGetValue(Pilot.Name, out var fights))
            _fights[Pilot.Name] = fights = [];
        fights.Add([time, _firstKill ?? _run.Seconds, _foes.Count(foe => foe.IsDown), _foes.Sum(foe => foe.Lost), _squad.Sum(Lost), _squad.Count(member => member.IsDestroyed),
            _switches * 60f / most, _distance / most, _offFront / most, _onPlayers / most, _onToughest / most, _unseen, _furthest, _firstShot ?? _run.Seconds,
            _back / Mathf.Max(_idle, 0.01f)]);
        Clear();
        _nextAt = Time.time + Pause;
    }

    private void Spawn(Rigidbody2D player)
    {
        foreach (var health in player.transform.root.GetComponentsInChildren<HealthHandler>())
            health.ToggleInvulnerable(true);
        for (var i = 0; i < _run.Squad.Count; i++)
        {
            var variant = _run.Squad[i];
            var loadout = UnitLoadouts.Build(UnitVehicles.For(variant, EnemyVehicles.Chassis(variant)), variant.Loadout, GameItems.Load().All);
            var member = AiVehicles.Spawn(loadout, AiVehicles.FreeSpotNear(_run.At + new Vector2(Beside(i, _run.Squad.Count), -Spacing)), UnitSide.Player, player.transform, $"bench member {i}");
            member.Gunnery = _run.Gunnery;
            member.Tactics = Pilot.Level == 0 ? null : (TacticsLevel)Pilot.Level;
            member.Habit = Pilot.Habit;
            _squad.Add(member);
        }

        var order = _run.Order == OrderKind.Guard ? UnitOrder.Guard(new Site(_run.At)) : _run.Order == OrderKind.Hold ? UnitOrder.Hold : _run.Order == OrderKind.Follow ? UnitOrder.Follow : UnitOrder.Engage;
        foreach (var member in _squad)
            member.Command(order);

        _startedAt = Time.time + Lead;
        _foesCame = false;
        _firstKill = _firstShot = null;
        _engaged = _distance = _offFront = _onPlayers = _onToughest = _furthest = _idle = _back = 0f;
        _switches = _unseen = 0;
    }

    private void SpawnFoes()
    {
        _foesCame = true;
        for (var i = 0; i < _run.Count; i++)
            _foes.AddRange(Foe.Spawn(_run.Foes[i % _run.Foes.Count], _run.At + new Vector2(Beside(i, _run.Count), _run.Distance)));
        _shots = _squad.Sum(member => member.Shots);
    }

    private void WatchIdle()
    {
        foreach (var member in _squad)
        {
            var weapon = member.GetComponentInChildren<PlayerWeaponHandler>();
            if (weapon == null || Time.time < _startedAt - Lead / 2f)
                continue;
            _idle += Time.deltaTime;
            if (weapon.transform.right.y < 0f)
                _back += Time.deltaTime;
        }
    }

    private void WatchHabits()
    {
        var standing = _foes.Where(foe => !foe.IsDown).ToList();
        if (_run.Hides)
            foreach (var foe in standing)
                foe.Hide((Time.time - _startedAt) % (Hidden * 2f) >= Hidden);
        var players = standing.OrderByDescending(foe => (foe.At - _run.At).sqrMagnitude).FirstOrDefault();
        var toughest = standing.OrderByDescending(foe => foe.Full).FirstOrDefault();
        if (players != null)
            PlayerFire.At(players.At);
        foreach (var member in _squad.Where(member => !member.IsDestroyed))
        {
            _furthest = Mathf.Max(_furthest, (member.Position - (member.ActingOn == AiOrder.Hold ? member.HoldPosition : _run.At)).magnitude);
            if (!member.IsEngaged || member.EngageTarget is not { } target)
                continue;
            var opponent = Tactician.OpponentOf(target);
            if (players?.Has(opponent) == true)
                _onPlayers += Time.deltaTime;
            if (toughest?.Has(opponent) == true)
                _onToughest += Time.deltaTime;
        }

        var shots = _squad.Sum(member => member.Shots);
        if (shots > _shots)
        {
            _firstShot ??= Time.time - _startedAt;
            if (_squad.All(member => !member.IsEngaged))
                _unseen += shots - _shots;
        }

        _shots = shots;
    }

    private void Watch()
    {
        foreach (var foe in _foes)
            foe.Look();
        WatchHabits();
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
            $"{string.Join(",", _run.Squad.Select(variant => variant.Id))} on {_run.Order} against {_run.Count} {string.Join(",", _run.Foes)}: fight {Mathf.Max(_fight, 0)} of {_run.Passes * _run.Pilots.Count},{_time / Mathf.Max(_frames, 1) * 1000f:0.0} ms a frame, done {Done}"));
        foreach (var (pilot, fights) in _fights.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            report.Append($"\n{pilot} ({fights.Count}): ").Append(string.Join(", ", Measures.Select((measure, i) => $"{measure} {Mean(fights.Select(fight => fight[i]).ToList())}")));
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

    // The ground a squad on Guard stands round.
    private sealed class Site(Vector2 at) : IWardTarget
    {
        public bool Exists => true;

        public System.Numerics.Vector2 Position => new(at.x, at.y);

        public float Reach => 4f;

        public bool Drives => false;

        public AiVehicle? Vehicle => null;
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

        public Vector2 At => _vehicle != null ? _vehicle.Position : _core != null ? (Vector2)_core.transform.position : (Vector2)_root.transform.position;

        // What the foe can take when whole: a vehicle's pools, or the essential components of any other.
        public float Full => _vehicle != null ? _vehicle.Status.MaxHealth + _vehicle.Status.MaxArmor + _vehicle.Status.MaxShield
            : _core == null ? 0f : _core._essentialComponents.Where(part => part != null).Sum(part => part._structureHealth + part._armorValue);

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

        // A vehicle that hides is out of its opponents' sight and out of reach of their shots.
        public void Hide(bool hides)
        {
            if (_vehicle == null || _vehicle.Unnoticed == hides)
                return;
            _vehicle.Unnoticed = hides;
            _vehicle.Health.ToggleInvulnerable(hides);
        }

        public void Remove()
        {
            if (_root != null)
                Destroy(_vehicle == null && _root.transform.parent != null ? _root.transform.root.gameObject : _root);
        }
    }
}
