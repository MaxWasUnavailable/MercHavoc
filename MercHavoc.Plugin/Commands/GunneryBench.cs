using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gunnery;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Piloting;
using MercHavoc.Common.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>What a gunnery bench measures.</summary>
/// <param name="Shooter">The variant that fires.</param>
/// <param name="Target">The variant fired at.</param>
/// <param name="At">From where on lanes are looked for, to the right and up.</param>
/// <param name="Distance">How far ahead of its shooter a target is.</param>
/// <param name="Sway">How far a target drives to either side of its place, back and forth; 0 to stand.</param>
/// <param name="Seconds">How long a pass takes.</param>
/// <param name="Passes">How often the lanes are run, with vehicles of their own each time.</param>
/// <param name="Lanes">The lanes of a pass.</param>
internal sealed record GunneryRun(Variant Shooter, Variant Target, Vector2 At, float Distance, float Sway, float Seconds, int Passes, IReadOnlyList<GunneryLane> Lanes);

/// <summary>A lane of a gunnery bench: the skill of its shooter, null for none, and what the report calls it.</summary>
/// <param name="Fights">True for a target that an AI drives, on Hold, and that fires back with the shooter's skill.</param>
/// <param name="Piloting">The piloting of a target that fights; null for none.</param>
internal sealed record GunneryLane(string Name, GunnerySkill? Skill, bool Fights = false, PilotingLevel? Piloting = null)
{
    /// <summary>True for the lanes the others are compared with.</summary>
    public bool IsBase => Fights ? Piloting == null : Skill == null;

    /// <summary>A lane whose shooter has no gunnery.</summary>
    public static readonly GunneryLane None = new("none", null);
}

/// <summary>
///     Measures how vehicles shoot, for `merc-gunnery lanes`: lanes on strips clear of terrain, each with an enemy-side shooter on Hold and a
///     player-side target of its own, which has far more health than it can lose and is driven by the bench, not by an AI. The
///     skills move on by a strip with every pass, so that none keeps a strip to itself.
/// </summary>
internal sealed class GunneryBench : MonoBehaviour
{
    private const float LaneSpacing = 24f;

    // Clear ground kept round a lane, beside a sway of at least so much so that runs with less use the same strips, and how
    // many strips of a row and rows of strips are looked at for lanes.
    private const float LaneMargin = 5f;
    private const float LeastSway = 8f;
    private const int StripsPerRow = 12;
    private const int Rows = 8;
    private const int TerrainLayer = 0;
    private const float Health = 100000f;
    private const float Pushed = 1f;
    private const double DamageFactor = 0.14;
    private const double FightingDistance = 60;

    // How long shots in flight get to land after a pass, and the scene to clear before the next one.
    private const float Landing = 3f;
    private const float Clearing = 1f;

    private static GunneryBench? _instance;

    private readonly List<Lane> _lanes = [];
    private readonly List<Result> _results = [];
    private GunneryRun _run = null!;
    private List<Vector2> _strips = [];
    private float _started;
    private int _pass;
    private float _slowest = 1f;
    private float _fastest = 1f;

    /// <summary>Starts <paramref name="run" /> in place of the running bench.</summary>
    /// <exception cref="CommandException">There isn't clear ground for every lane.</exception>
    public static void Begin(GunneryRun run)
    {
        Stop();
        var strips = Strips(run);
        if (strips.Count < run.Lanes.Count)
            throw new CommandException($"Clear ground for {strips.Count} of {run.Lanes.Count} lanes from {run.At.x:0},{run.At.y:0}");
        var host = new GameObject("MercHavoc gunnery bench") { hideFlags = HideFlags.HideAndDontSave };
        _instance = host.AddComponent<GunneryBench>();
        _instance._run = run;
        _instance._strips = strips;
        _instance.Field();
    }

    // Where the shooters stand: the strips clear of terrain, to the right of the first and in rows above it.
    private static List<Vector2> Strips(GunneryRun run)
    {
        var size = new Vector2(2f * (Mathf.Max(run.Sway, LeastSway) + LaneMargin),run.Distance + 2f * LaneMargin);
        var ahead = new Vector2(0f, run.Distance);
        // Shooters go for the nearest opponent, so the player's unit has to be further off than their targets.
        var player = PlayerUnit.Position();
        var apart = run.Distance + LaneSpacing;
        return Enumerable.Range(0, Rows)
            .SelectMany(row => Enumerable.Range(0, StripsPerRow).Select(strip => run.At + new Vector2(LaneSpacing * strip, row * (run.Distance + 2f * LaneSpacing))))
            .Where(from => player is not { } at || Vector2.Distance(from, at) > apart && Vector2.Distance(from + ahead, at) > apart)
            .Where(from => GroundSpots.Walkable(from) &&GroundSpots.Walkable(from + ahead) &&
                           Physics2D.OverlapBox(from + ahead / 2f, size, 0f, 1 << TerrainLayer) == null)
            .Take(run.Lanes.Count)
            .ToList();
    }

    /// <summary>What the running bench has measured so far.</summary>
    public static string Report() => _instance == null ? "No gunnery bench" : _instance.Describe();

    /// <summary>Ends the running bench and removes its vehicles.</summary>
    public static void Stop()
    {
        if (_instance == null)
            return;
        _instance.Clear();
        Destroy(_instance.gameObject);
        _instance = null;
    }

    private float Elapsed => Time.time - _started;

    private bool IsDone => _pass >= _run.Passes;

    private void Field()
    {
        for (var i = 0; i < _run.Lanes.Count; i++)
        {
            var gunnery = _run.Lanes[(i + _pass) % _run.Lanes.Count];
            var from = _strips[i];
            var shooter = EnemyVehicles.Spawn(_run.Shooter, from, DamageFactor, FightingDistance);
            shooter.Command(AiOrder.Hold);
            shooter.Gunnery = gunnery.Skill;

            var place = from + new Vector2(0f, _run.Distance);
            var loadout = UnitLoadouts.Build(UnitVehicles.For(_run.Target, EnemyVehicles.Chassis(_run.Target)), _run.Target.Loadout, GameItems.Load().All);
            var target = AiVehicles.Spawn(loadout, place, UnitSide.Player, null, $"bench target {i}");
            target.enabled = gunnery.Fights;
            if (gunnery.Fights)
            {
                target.Command(AiOrder.Hold);
                target.Gunnery = gunnery.Skill;
                target.Piloting = gunnery.Piloting;
            }

            foreach (var vehicle in new[] { shooter, target })
            {
                vehicle.Health.SetRegeneration(false, 0f, 0f, 0f);
                vehicle.Health.SetArmor(0f, 0f);
                vehicle.Health.SetShield(0f, 0f);
                vehicle.Health.SetHealth(Health, Health);
            }

            _lanes.Add(new Lane(gunnery,shooter, target, target.GetComponentInChildren<P_MoveController>(), place));
        }

        _started = Time.time;
    }

    private void Clear()
    {
        foreach (var vehicle in _lanes.SelectMany(lane => new[] { lane.Shooter, lane.Target }).Where(vehicle => vehicle != null))
            Destroy(vehicle.gameObject);
        _lanes.Clear();
    }

    private void Update()
    {
        if (IsDone)
            return;
        _slowest = Mathf.Min(_slowest, Time.timeScale);
        _fastest = Mathf.Max(_fastest, Time.timeScale);
        if (_lanes.Count == 0)
        {
            if (Elapsed > _run.Seconds + Landing + Clearing)
                Field();
            return;
        }

        foreach (var lane in _lanes.Where(lane => lane.IsThere))
        {
            if (Elapsed > _run.Seconds)
                lane.Shooter.HoldsFire = lane.Target.HoldsFire = true;
            else if (lane.Shooter.Shots > 0)
                lane.FirstShot ??= Elapsed;
        }

        if (Elapsed <= _run.Seconds + Landing)
            return;
        _results.AddRange(_lanes.Where(lane => lane.IsThere)
            .Select(lane => new Result(lane.Gunnery,Health - lane.Target.Status.Health, lane.Shooter.Shots, lane.Target.HitsTaken, lane.FirstShot, lane.Driven / Elapsed,
                Health - lane.Shooter.Status.Health, lane.Off)));
        Clear();
        _pass++;
    }

    private void FixedUpdate()
    {
        foreach (var lane in _lanes.Where(lane => lane.IsThere))
        {
            var off = lane.Target.Position - lane.Place;
            lane.Off = Mathf.Max(lane.Off, off.magnitude);
            lane.Driven += (lane.Target.Position - lane.Last).magnitude;
            lane.Last = lane.Target.Position;
            if (lane.Gunnery.Fights)
                continue;
            if (Mathf.Abs(off.x) > _run.Sway)
                lane.Way = -Mathf.Sign(off.x);
            lane.Mover.ControllerInput = true;
            // Hits push a standing target off its place, to which it steps back.
            lane.Mover.MoveVector = _run.Sway > 0f ? new Vector2(lane.Way, Mathf.Clamp(-off.y * 0.2f, -0.5f, 0.5f)).normalized
                : off.magnitude > Pushed ? -off.normalized : Vector2.zero;
        }
    }

    private string Describe()
    {
        var report = new StringBuilder(FormattableString.Invariant(
            $"{_run.Shooter.Id} on {_run.Target.Id} at {_run.Distance:0}, sway {_run.Sway:0.#}, {_run.Seconds:0} s, game speed x{_slowest:0.##} to x{_fastest:0.##}, pass {Math.Min(_pass + 1, _run.Passes)} of {_run.Passes}, done {IsDone}"));
        var without = _results.Where(result => result.Gunnery.IsBase).Select(result => result.Damage).DefaultIfEmpty(0f).Average();
        foreach (var gunnery in _results.GroupBy(result => result.Gunnery).OrderBy(group => !group.Key.IsBase).ThenBy(group => group.Key.Name))
        {
            var lanes = gunnery.ToList();
            var mean = lanes.Average(lane => lane.Damage);
            var deviation = Deviation(lanes.Select(lane => lane.Damage).ToList());
            var error = deviation / Mathf.Sqrt(lanes.Count);
            var share = without > 0f ? FormattableString.Invariant($" = {mean / without * 100f:0} +-{error / without * 100f:0} of none's") : "";
            report.Append(FormattableString.Invariant(
                $"\ngunnery {gunnery.Key.Name}: {lanes.Count} lanes, damage {mean:0} (deviation {deviation:0}, error {error:0}){share}, shots {lanes.Average(lane => lane.Shots):0}, hits {lanes.Average(lane => lane.Hits):0}, first shot {lanes.Average(lane => lane.FirstShot ?? _run.Seconds):0.00} s, target speed {lanes.Average(lane => lane.Speed):0.0}"));
            if (gunnery.Key.Fights)
                report.Append(FormattableString.Invariant(
                    $", target deals {lanes.Average(lane => lane.Dealt):0} (deviation {Deviation(lanes.Select(lane => lane.Dealt).ToList()):0}), at most {lanes.Max(lane => lane.Off):0.0} off its place"));
        }

        return report.ToString();
    }

    private static float Deviation(IReadOnlyList<float> values)
    {
        var mean = values.Average();
        return values.Count < 2 ? 0f : Mathf.Sqrt(values.Sum(value => (value - mean) * (value - mean)) / (values.Count - 1));
    }

    private sealed record Result(GunneryLane Gunnery, float Damage, int Shots, int Hits, float? FirstShot, float Speed, float Dealt, float Off);

    private sealed class Lane(GunneryLane gunnery, AiVehicle shooter, AiVehicle target, P_MoveController mover, Vector2 place)
    {
        public readonly GunneryLane Gunnery = gunnery;
        public readonly AiVehicle Shooter = shooter;
        public readonly AiVehicle Target = target;
        public readonly P_MoveController Mover = mover;
        public readonly Vector2 Place = place;
        public float? FirstShot;
        public float Way = 1f;
        public float Off;
        public float Driven;
        public Vector2 Last = place;

        public bool IsThere => Shooter != null && Target != null;
    }
}
