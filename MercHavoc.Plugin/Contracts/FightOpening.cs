using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Allies;
using MercHavoc.Common.Units;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Measures how a contract's fight opens, for `force opening`: where each unit of the force's start stands against the
///     player's side and whether they have a line of sight (<see cref="SightLines" />), then the seconds until the first
///     line of sight, the first one within an AI vehicle's detection radius, each side's first shot and the first damage to
///     each side, and how near each unit is by now. The clock starts with the force's first unit. A shot is a vehicle's own count
///     (<see cref="AiVehicle.Shots" />) or a projectile of its side in the scene, which it searches for ten times a second,
///     so it only runs while a measurement was asked for.
/// </summary>
internal sealed class FightOpening : MonoBehaviour
{
    private const float Interval = 0.1f;

    // The half width of a unit whose sight lines are checked.
    private const float HalfWidth = 3f;

    private static FightOpening? _instance;

    private readonly Dictionary<string, string> _firsts = new();
    private readonly List<string> _start = [];
    private float? _health;
    private float? _started;
    private float _next;
    private float _nearest = float.PositiveInfinity;

    /// <summary>Waits for the next start of a contract's force and measures it.</summary>
    public static void Watch()
    {
        if (_instance != null)
            Destroy(_instance.gameObject);
        var host = new GameObject("MercHavoc fight opening") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        _instance = host.AddComponent<FightOpening>();
    }

    /// <summary>What the last measurement found.</summary>
    public static string Report() => _instance == null ? "Nothing is measured; use 'force opening watch' before deploying" : _instance.Describe();

    private void Update()
    {
        if (Time.time < _next)
            return;
        _next = Time.time + Interval;
        var units = ForceDirector.Units();
        if (units.Count == 0)
            return;

        var squad = SightLines.PlayerSide();
        if (_started == null)
            Begin(units, squad);
        if (squad.Count == 0)
            return;

        foreach (var unit in units)
        {
            var near = squad.OrderBy(s => Vector2.Distance(s, unit.Position)).First();
            _nearest = Mathf.Min(_nearest, Vector2.Distance(near, unit.Position));
            foreach (var seen in squad.Where(s => SightLines.Open(unit.Position, s, HalfWidth)))
            {
                First("line of sight", $"{unit.Name} at {Vector2.Distance(seen, unit.Position):0}");
                if (Vector2.Distance(seen, unit.Position) <= AiTuning.Default.DetectionRadius)
                    First("line of sight in detection radius", $"{unit.Name} at {Vector2.Distance(seen, unit.Position):0}");
            }
        }

        if (AiVehicles.OnSide(UnitSide.Enemy).Any(v => v.Shots > 0) || Flying(UnitSides.EnemyProjectileLayer))
            First("enemy shot", $"nearest {_nearest:0}");
        if (AiVehicles.OnSide(UnitSide.Player).Any(v => v.Shots > 0) || Flying(UnitSides.PlayerProjectileLayer))
            First("squad shot", $"nearest {_nearest:0}");
        foreach (var vehicle in AiVehicles.All)
            if (vehicle.HitsTaken > 0)
                First($"hit on the {(vehicle.Side == UnitSide.Enemy ? "enemy" : "squadmates")}", vehicle.name);
        if (PlayerUnit.Handler() is { } handler && handler != null)
        {
            var total = handler._currentHealth + handler._currentArmor + handler._currentShield;
            if (_health is { } before && total < before - 0.5f)
                First("damage to the player's unit", $"{before - total:0}");
            _health = total;
        }
    }

    private void Begin(IReadOnlyList<EnemyUnit> units, IReadOnlyList<Vector2> squad)
    {
        _started = Time.time;
        _start.Add($"squad at {string.Join(" ", squad.Select(At))}");
        foreach (var unit in units)
        {
            var others = units.Where(u => u.Id != unit.Id).Select(u => Vector2.Distance(u.Position, unit.Position)).DefaultIfEmpty(float.NaN).Min();
            _start.Add($"{unit.Name} at {At(unit.Position)}: " +
                       string.Join(", ", squad.Select(s => $"{Vector2.Distance(s, unit.Position):0} {(SightLines.Open(unit.Position, s, HalfWidth) ? "IN SIGHT" : "hidden")}")) +
                       $"; ground {GroundSpots.Refusal(unit.Position, 1f, 1) ?? "clear"}; next unit {others:0.#}");
        }
    }

    private void First(string what, string detail)
    {
        if (!_firsts.ContainsKey(what))
            _firsts[what] = $"{what}: {Time.time - _started:0.0}s ({detail})";
    }

    private static bool Flying(int layer) =>
        Object.FindObjectsByType<ProjectileHitHandler>(FindObjectsSortMode.None).Any(p => p.gameObject.layer == layer) ||
        Object.FindObjectsByType<BeamProjectileHandler>(FindObjectsSortMode.None).Any(p => p.gameObject.layer == layer);

    private string Describe() =>
        _started is not { } started
            ? "Waiting for a contract's force"
            : string.Join("\n", _start.Concat(_firsts.Values).Append($"{Time.time - started:0.0}s in; nearest so far {_nearest:0}; {Now()}"));

    private static string Now()
    {
        var squad = SightLines.PlayerSide();
        return squad.Count == 0
            ? "no one left on the player's side"
            : $"now {string.Join(", ", ForceDirector.Units().Select(u => $"{u.Name} {squad.Min(s => Vector2.Distance(s, u.Position)):0}"))}";
    }

    private static string At(Vector2 at) => $"({at.x:0}, {at.y:0})";
}
