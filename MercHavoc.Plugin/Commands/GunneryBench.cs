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
using MercHavoc.Damage;
using MercHavoc.Damage.Core;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>What a gunnery bench measures.</summary>
/// <param name="Shooter">What fires.</param>
/// <param name="Target">The variant fired at.</param>
/// <param name="At">From where on lanes are looked for, to the right and up.</param>
/// <param name="Distance">How far ahead of its shooter a target is.</param>
/// <param name="Sway">How far a target drives to either side of its place, back and forth; 0 to stand.</param>
/// <param name="Seconds">How long a pass takes.</param>
/// <param name="Passes">How often the lanes are run, with vehicles of their own each time.</param>
/// <param name="Lanes">The lanes of a pass.</param>
/// <param name="Arms">The part of their structure the arms of a target have to start with, left and right; null for a target without weapon sections.</param>
internal sealed record GunneryRun(IBenchShooterKind Shooter, Variant Target, Vector2 At, float Distance, float Sway, float Seconds, int Passes, IReadOnlyList<GunneryLane> Lanes,
    (float Left, float Right)? Arms = null);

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
    private const string LeftArm = "arm-left";
    private const string RightArm = "arm-right";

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
    private float _framesTook;
    private int _frames;

    /// <summary>Starts <paramref name="run" /> in place of the running bench.</summary>
    /// <exception cref="CommandException">There isn't clear ground for every lane.</exception>
    public static void Begin(GunneryRun run)
    {
        Stop();
        MountBench.Stop();
        var strips = Strips(run.At, run.Distance, run.Sway, run.Lanes.Count);
        if (strips.Count < run.Lanes.Count)
            throw new CommandException($"Clear ground for {strips.Count} of {run.Lanes.Count} lanes from {run.At.x:0},{run.At.y:0}");
        var host = new GameObject("MercHavoc gunnery bench") { hideFlags = HideFlags.HideAndDontSave };
        _instance = host.AddComponent<GunneryBench>();
        _instance._run = run;
        _instance._strips = strips;
        _instance.Field();
    }

    /// <summary>
    ///     Where the shooters of at most <paramref name="lanes" /> lanes stand: the strips clear of terrain, to the right of the first at
    ///     <paramref name="at" /> and in rows above it, with room for targets <paramref name="distance" /> ahead that drive
    ///     <paramref name="sway" /> to either side.
    /// </summary>
    internal static List<Vector2> Strips(Vector2 at, float distance, float sway, int lanes)
    {
        var size = new Vector2(2f * (Mathf.Max(sway, LeastSway) + LaneMargin), distance + 2f * LaneMargin);
        var ahead = new Vector2(0f, distance);
        // Shooters go for the nearest opponent, so the player's unit has to be further off than their targets.
        var player = PlayerUnit.Position();
        var apart = distance + LaneSpacing;
        return Enumerable.Range(0, Rows)
            .SelectMany(row => Enumerable.Range(0, StripsPerRow).Select(strip => at + new Vector2(LaneSpacing * strip, row * (distance + 2f * LaneSpacing))))
            .Where(from => player is not { } unit || Vector2.Distance(from, unit) > apart && Vector2.Distance(from + ahead, unit) > apart)
            .Where(from => GroundSpots.Walkable(from) && GroundSpots.Walkable(from + ahead) &&
                           Physics2D.OverlapBox(from + ahead / 2f, size, 0f, 1 << TerrainLayer) == null)
            .Take(lanes)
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
            var shooter = _run.Shooter.Spawn(from, gunnery.Skill);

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

            var sections = _run.Arms is { } arms ? SectionDamage.Attach(target.gameObject, loadout, [ArmAt(LeftArm, arms.Left), ArmAt(RightArm, arms.Right)], VehicleRole.Ally) : null;
            if (sections != null)
                target.KnowArms(sections);
            Toughen(target);
            _lanes.Add(new Lane(gunnery, shooter, target, target.GetComponentInChildren<P_MoveController>(), sections, place));
        }

        _started = Time.time;
    }

    private static SectionState ArmAt(string arm, float structure) => new(arm, structure, structure, [], []);

    /// <summary>Gives <paramref name="vehicle" /> far more health than it can lose.</summary>
    internal static void Toughen(AiVehicle vehicle)
    {
        vehicle.Health.SetRegeneration(false, 0f, 0f, 0f);
        vehicle.Health.SetArmor(0f, 0f);
        vehicle.Health.SetShield(0f, 0f);
        vehicle.Health.SetHealth(Health, Health);
    }

    /// <summary>The health a toughened <paramref name="vehicle" /> has lost.</summary>
    internal static float Lost(AiVehicle vehicle) => Health - vehicle.Status.Health;

    private void Clear()
    {
        foreach (var lane in _lanes)
        {
            if (lane.Shooter.IsThere)
                lane.Shooter.Remove();
            if (lane.Target != null)
                Destroy(lane.Target.gameObject);
        }

        _lanes.Clear();
    }

    private void Update()
    {
        if (IsDone)
            return;
        _slowest = Mathf.Min(_slowest, Time.timeScale);
        _fastest = Mathf.Max(_fastest, Time.timeScale);
        _framesTook += Time.unscaledDeltaTime;
        _frames++;
        if (_lanes.Count == 0)
        {
            if (Elapsed > _run.Seconds + Landing + Clearing)
                Field();
            return;
        }

        foreach (var lane in _lanes.Where(lane => lane.IsThere))
        {
            if (Elapsed > _run.Seconds)
            {
                lane.Shooter.CeaseFire();
                lane.Target.HoldsFire = true;
            }
            else if (lane.Shooter.Shots > 0)
                lane.FirstShot ??= Elapsed;
        }

        if (Elapsed <= _run.Seconds + Landing)
            return;
        _results.AddRange(_lanes.Where(lane => lane.IsThere)
            .Select(lane => new Result(lane.Gunnery, Lost(lane.Target), lane.Shooter.Shots, lane.Target.HitsTaken, lane.FirstShot, lane.Driven / Elapsed,
                lane.Shooter.Lost, lane.Target.Shots, lane.Off, lane.OffTime / Elapsed, lane.Structure(LeftArm), lane.Structure(RightArm))));
        Clear();
        _pass++;
    }

    private void FixedUpdate()
    {
        foreach (var lane in _lanes.Where(lane => lane.IsThere))
        {
            var off = lane.Target.Position - lane.Place;
            lane.Off = Mathf.Max(lane.Off, off.magnitude);
            lane.OffTime += off.magnitude * Time.fixedDeltaTime;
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
            $"{_run.Shooter.Name} on {_run.Target.Id} at {_run.Distance:0}, sway {_run.Sway:0.#}, {_run.Seconds:0} s, game speed x{_slowest:0.##} to x{_fastest:0.##}, {_framesTook / Math.Max(1, _frames) * 1000f:0.0} ms a frame, pass {Math.Min(_pass + 1, _run.Passes)} of {_run.Passes}, done {IsDone}"));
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
                    $", target deals {lanes.Average(lane => lane.Dealt):0} (deviation {Deviation(lanes.Select(lane => lane.Dealt).ToList()):0}) with {lanes.Average(lane => lane.Fired):0} shots, {lanes.Average(lane => lane.MeanOff):0.0} off its place and at most {lanes.Max(lane => lane.Off):0.0}"));
            if (_run.Arms != null)
                report.Append(FormattableString.Invariant(
                    $", arms left with {lanes.Average(lane => lane.Left):0.00} and {lanes.Average(lane => lane.Right):0.00}, lost {lanes.Count(lane => lane.Left <= 0f)} and {lanes.Count(lane => lane.Right <= 0f)}"));
        }

        return report.ToString();
    }

    private static float Deviation(IReadOnlyList<float> values)
    {
        var mean = values.Average();
        return values.Count < 2 ? 0f : Mathf.Sqrt(values.Sum(value => (value - mean) * (value - mean)) / (values.Count - 1));
    }

    private sealed record Result(GunneryLane Gunnery, float Damage, int Shots, int Hits, float? FirstShot, float Speed, float Dealt, int Fired, float Off, float MeanOff, float Left, float Right);

    private sealed class Lane(GunneryLane gunnery, IBenchShooter shooter, AiVehicle target, P_MoveController mover, SectionedVehicle? sections, Vector2 place)
    {
        public readonly GunneryLane Gunnery = gunnery;
        public readonly IBenchShooter Shooter = shooter;
        public readonly AiVehicle Target = target;
        public readonly P_MoveController Mover = mover;
        public readonly Vector2 Place = place;
        public float? FirstShot;
        public float Way = 1f;
        public float Off;
        public float OffTime;
        public float Driven;
        public Vector2 Last = place;

        public bool IsThere => Shooter.IsThere && Target != null;

        public float Structure(string arm) => (float)(sections == null ? 0 : sections.Find(arm)?.State.Structure ?? 0);
    }
}
