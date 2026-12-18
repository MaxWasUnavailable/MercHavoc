using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.Units;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The units an escort objective fields (<see cref="EscortTerms" />): unarmed AI vehicles of its variant on the player's
///     side, spawned beside the player's unit, which follow it in file (<see cref="EscortWalk" />) until each is home at the
///     objective's destination, where it stands down. Each follows a goal without a body, which the group moves to whom it
///     follows, so the units form no squad (<c>AiSquads</c>). A stuck unit is moved along its way (<see cref="EscortStall" />).
///     A unit lost shows a notice naming it. They stand down when the mission ends or the contract's run does. Groups are kept by the id of the
///     objective that fields them; an escort objective for another's units reads that objective's group.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(PlayerHealthManager), nameof(PlayerHealthManager.OnPlayerDeath))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.OnMissionFailed))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.OnMissionFinish))]
internal sealed class EscortGroup : MonoBehaviour
{
    // A unit that is farther than this beyond its follow distance from whom it follows is to walk.
    private const float WalkSlack = 5f;

    private static readonly Dictionary<string, EscortGroup> Groups = new();
    private static bool _subscribed;

    private readonly List<Escortee> _units = [];
    private EscortTerms _terms = null!;
    private string _id = "";
    private Vector2 _destination;

    /// <summary>Raised with a unit's name when it is lost.</summary>
    public static event Action<string>? Lost;

    /// <summary>Raised with a unit's name when it is home.</summary>
    public static event Action<string>? Arrived;

    /// <summary>The units home and lost, those that couldn't be spawned among the lost.</summary>
    public EscortTally Tally =>
        new(_units.Count(u => u.Home), _units.Count(u => u.Lost) + _terms.Count - _units.Count);

    /// <summary>True while the units follow; false while they wait where they are.</summary>
    public bool Coming { get; private set; } = true;

    /// <summary>The units, in the order of their file.</summary>
    public IReadOnlyList<Escortee> Units => _units;

    /// <summary>The group the objective <paramref name="id" /> fields, or null.</summary>
    public static EscortGroup? Of(string id) => Groups.TryGetValue(id, out var group) && group != null ? group : null;

    /// <summary>Every group of the running mission.</summary>
    public static IEnumerable<EscortGroup> All => Groups.Values.Where(g => g != null);

    /// <summary>The positions of the units of the running mission that are on their way (not home, not lost).</summary>
    public static IEnumerable<Vector2> Standing() => All.SelectMany(g => g.Walking().Select(u => u.Position));

    /// <summary>The units of every group with their state, for <c>dump-state</c>.</summary>
    public static string Status() =>
        Groups.Count == 0 || !All.Any() ? "none" : string.Join("; ", All.Select(g => $"{g._id} ({(g.Coming ? "coming" : "waiting")}): " + string.Join(", ", g._units)));

    /// <summary>
    ///     Spawns the units of <paramref name="objective" /> beside <paramref name="near" /> and has them walk to
    ///     <paramref name="destination" />. Units that can't be spawned are logged and count as lost.
    /// </summary>
    public static EscortGroup Field(ContractObjective objective, Vector2 near, Vector2? destination)
    {
        Subscribe();
        foreach (var gone in Groups.Where(g => g.Value == null).Select(g => g.Key).ToList())
            Groups.Remove(gone);
        var group = new GameObject($"MercHavoc escort {objective.Id}").AddComponent<EscortGroup>();
        group._id = objective.Id;
        group._terms = objective.Spec!.Escort!;
        Groups[objective.Id] = group;
        if (destination is not { } to)
        {
            MercHavocPlugin.Log.Error($"Objective '{objective.Id}': the map has no {group._terms.Destination.Kind} to escort to; the units aren't fielded");
            return group;
        }

        group._destination = to;
        try
        {
            group.Spawn(near);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"Objective '{objective.Id}': escorted units of variant '{group._terms.Variant}' couldn't be spawned", e);
        }

        MercHavocPlugin.Log.Info($"Objective '{objective.Id}': escorting {group._units.Count} of {group._terms.Count} unit(s) " +
                                 $"to ({to.x:0}, {to.y:0}), {Vector2.Distance(near, to):0} units away: {string.Join(", ", group._units)}");
        return group;
    }

    /// <summary>Has the units on their way follow (<paramref name="come" />) or wait where they are.</summary>
    public void Order(bool come)
    {
        Coming = come;
        foreach (var unit in Walking())
            unit.Vehicle.Command(come ? AiOrder.Follow : AiOrder.Hold);
    }

    private void Spawn(Vector2 near)
    {
        if (!AiVehicles.IsAvailable)
            throw new InvalidOperationException($"Feature '{AiVehicles.FeatureName}' is disabled");
        var variant = UnitVariants.Parsed.Find(_terms.Variant) ?? throw new InvalidOperationException($"No variant '{_terms.Variant}'");
        var chassis = EnemyVehicles.Chassis(variant);
        var unarmed = variant.Loadout with { Weapons = [], WeaponGroups = [] };
        for (var number = 1; number <= _terms.Count; number++)
        {
            var name = EscortWalk.Name(variant.ShortName, number, _terms.Count);
            var loadout = UnitLoadouts.Build(UnitVehicles.For(variant, chassis), unarmed, GameItems.Load().All);
            loadout.name = $"MercHavoc escorted {name}";
            var goal = new GameObject($"Goal {name}").transform;
            goal.SetParent(transform, false);
            goal.position = near;
            var behaviour = new EscortBehaviour();
            var vehicle = AiVehicles.Spawn(loadout, AiVehicles.FreeSpotNear(near, GroundSpots.Walkable), UnitSide.Player, goal,
                $"MercHavoc escorted {name}", behaviour);
            _units.Add(new Escortee(name, vehicle, goal, behaviour));
        }
    }

    private IEnumerable<Escortee> Walking() => _units.Where(u => !u.Home && !u.Lost);

    private void Update()
    {
        foreach (var unit in _units.Where(u => u.Lost && !u.Reported))
        {
            unit.Reported = true;
            MercHavocPlugin.Log.Info($"Objective '{_id}': {unit.Name} lost at {Time.timeSinceLevelLoad:0}s");
            HudNotices.Show($"{unit.Name} lost");
            Lost?.Invoke(unit.Name);
        }

        var player = PlayerUnit.Position();
        var ahead = player;
        var place = 0;
        foreach (var unit in Walking().ToList())
        {
            if (EscortWalk.IsHome(ScenePlaces.ToVector(unit.Position), ScenePlaces.ToVector(_destination)))
            {
                unit.Arrive();
                MercHavocPlugin.Log.Info($"Objective '{_id}': {unit.Name} home at {Time.timeSinceLevelLoad:0}s, health {unit.Vehicle.Status.HealthFraction:0.00}");
                Arrived?.Invoke(unit.Name);
                continue;
            }

            var distance = EscortWalk.FollowDistance(place++);
            unit.Behaviour.Distance = distance;
            var follows = ahead;
            ahead = unit.Position;
            if (follows is not { } leader)
                continue;
            unit.Goal.position = leader;
            var walking = Coming && Vector2.Distance(unit.Position, leader) > distance + WalkSlack;
            if (unit.Stall.Update(Time.time, ScenePlaces.ToVector(unit.Position), walking, player is { } at ? Vector2.Distance(at, unit.Position) : null))
                Rescue(unit, leader);
        }
    }

    /// <summary>Moves the unit <paramref name="number" /> (from 1) along its way as if it were stuck; false when it isn't on its way.</summary>
    public bool Nudge(int number)
    {
        var walking = Walking().ToList();
        var index = walking.FindIndex(u => u == (number >= 1 && number <= _units.Count ? _units[number - 1] : null));
        if (index < 0 || (index == 0 ? PlayerUnit.Position() : walking[index - 1].Position) is not { } leader)
            return false;
        Rescue(walking[index], leader);
        return true;
    }

    private void Rescue(Escortee unit, Vector2 leader)
    {
        if (AiVehicleWays.Along(unit.Vehicle, leader, EscortStall.Step) is not { } along)
            return;
        var spot = AiVehicles.FreeSpotNear(along, GroundSpots.Walkable);
        MercHavocPlugin.Log.Info($"Objective '{_id}': {unit.Name} was stuck at ({unit.Position.x:0}, {unit.Position.y:0}); moved to ({spot.x:0}, {spot.y:0})");
        unit.Vehicle.Teleport(spot);
    }

    private static void Subscribe()
    {
        if (_subscribed)
            return;
        _subscribed = true;
        PlayerHealthManager.OnPlayerDeath += StandDownAll;
        PlayerExitHandler.OnMissionFailed += StandDownAll;
        PlayerExitHandler.OnMissionFinish += StandDownAll;
        ContractRun.Ended += _ => StandDownAll();
    }

    // The mission is over: no unit is lost or arrives any more.
    private static void StandDownAll()
    {
        foreach (var group in All.ToList())
        {
            foreach (var unit in group.Walking())
                unit.Vehicle.StandDown();
            group.enabled = false;
        }
    }

    /// <summary>An escorted unit.</summary>
    internal sealed class Escortee(string name, AiVehicle vehicle, Transform goal, EscortBehaviour behaviour)
    {
        public string Name { get; } = name;
        public AiVehicle Vehicle { get; } = vehicle;
        public Transform Goal { get; } = goal;
        public EscortBehaviour Behaviour { get; } = behaviour;
        public EscortStall Stall { get; } = new();
        public bool Home { get; private set; }
        public bool Reported { get; set; }
        public bool Lost => !Home && (Vehicle == null || Vehicle.Status.Destroyed);
        public Vector2 Position => Vehicle == null ? Goal.position : Vehicle.Position;

        public void Arrive()
        {
            Home = true;
            Vehicle.StandDown();
        }

        public override string ToString() =>
            $"{Name} {(Lost ? "lost" : Home ? "home" : Vehicle.State)} at ({Position.x:0}, {Position.y:0}), health {(Lost ? 0 : Vehicle.Status.HealthFraction):0.00}";
    }

    /// <summary>Follows its goal at the distance its place in the file asks, and never roams.</summary>
    internal sealed class EscortBehaviour : IAiBehaviour
    {
        public float Distance { get; set; } = EscortWalk.LeadDistance;

        public AiTuning Tuning => AiTuning.Default with { FollowDistance = Distance, RoamRadius = 0f };

        public AiOrder Decide(AiOrder ordered, AiSituation situation) => ordered;
    }
}
