using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.Units;
using UI.TacMap;
using UI.TacRadar;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The units an escort objective fields (<see cref="EscortTerms" />): AI vehicles on the player's side of the variant its
///     terms field at the contract's difficulty, without their weapons unless the terms keep them (mounted turrets stay), and
///     never engaging on order but firing at what they see unless stranded; spawned beside the player's unit, which follow it in file (<see cref="EscortWalk" />) until each is home at the
///     objective's destination, where it stands down. Units stranded at a work objective are fielded beside it and hold,
///     taking no orders and holding their fire (<see cref="AiVehicle.HoldsFire" />), until it is done; until the player's
///     unit has been near them no enemy notices them (<see cref="AiVehicle.Unnoticed" />), and assault waves and hunting
///     squads hold. Units start with their terms' hull share of full health. Each follows a goal
///     without a body, which the group moves to whom it follows, so the units form no squad (<c>AiSquads</c>). A stuck unit is moved along its way (<see cref="EscortStall" />).
///     A column's units (<see cref="EscortTerms.Column" />) are spawned at the end of the map's escort path nearer the player's unit and
///     drive it to its other end, their goals moved to their route points and their speed set ten times a second as
///     <see cref="EscortColumn" /> says.
///     A unit lost shows a notice naming it. The first undecided objective counting the units marks them
///     (<see cref="Marks" />), and while one is on its way the destination is a green diamond on the tac map and the radar,
///     kept at the radar's edge while out of its range. They stand down when the mission fails or is finished, the main
///     unit is lost or the contract's run ends otherwise; once the mission is completed, units a bonus objective still
///     counts walk on. Groups are kept by the id of the objective that fields them; an escort objective for another's units
///     reads that objective's group.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(PlayerHealthManager), nameof(PlayerHealthManager.OnPlayerDeath))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.OnMissionFailed))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.OnMissionFinish))]
internal sealed class EscortGroup : MonoBehaviour
{
    // A unit that is farther than this beyond its follow distance from whom it follows is to walk.
    private const float WalkSlack = 5f;

    // Seconds between changes to the column's driving.
    private const float PaceInterval = 0.1f;

    // Seconds of its top speed a vehicle coasts on after backing off.
    private const float BackOffCoast = 0.2f;

    /// <summary>The colour of the destination's marks.</summary>
    public static readonly Color DestinationColor = new(0.44f, 0.83f, 0.44f);

    private static readonly Dictionary<string, EscortGroup> Groups = new();
    private static bool _subscribed;

    private readonly List<Escortee> _units = [];
    private readonly List<ObjectiveTarget> _counters = [];
    private EscortTerms _terms = null!;
    private EscortFielding _fielding;
    private string _id = "";
    private Vector2 _destination;
    private TacMapMarker? _mapMarker;
    private GameObject? _radarMark;
    private TacRadarMarkerData? _radarData;
    private ObjectiveTarget? _strandedAt;
    private bool _stranded;
    private readonly StrandedWaves _waves = new();
    private EscortColumn? _column;
    private float _nextPace;
    private bool _contactLogged;

    /// <summary>Raised with a unit's name when it is lost.</summary>
    public static event Action<string>? Lost;

    /// <summary>Raised with a unit's name when it is home.</summary>
    public static event Action<string>? Arrived;

    /// <summary>The units home and lost, those that couldn't be spawned among the lost.</summary>
    public EscortTally Tally
    {
        get
        {
            int home = 0, lost = _terms.Count - _units.Count;
            foreach (var unit in _units)
                if (unit.Home)
                    home++;
                else if (unit.Lost)
                    lost++;
            return new EscortTally(home, lost);
        }
    }

    /// <summary>True while the units follow; false while they wait where they are or are stranded.</summary>
    public bool Coming { get; private set; } = true;

    /// <summary>Whether the units follow, wait on the player's order or are stranded.</summary>
    public EscortMove Move => _stranded ? EscortMove.Stranded : Coming ? EscortMove.Coming : EscortMove.Waiting;

    /// <summary>The units, in the order of their file.</summary>
    public IReadOnlyList<Escortee> Units => _units;

    /// <summary>Where the units are bound.</summary>
    public Vector2 Destination => _destination;

    /// <summary>The destination's mark on the radar, or null without one.</summary>
    public Sprite? DestinationSprite => _radarData != null ? _radarData.MarkerSprite : null;

    /// <summary>True once the group has stood down with the mission.</summary>
    public bool StoodDown => !enabled;

    /// <summary>The groups of the running mission; destroyed ones read as null.</summary>
    public static Dictionary<string, EscortGroup>.ValueCollection Fielded => Groups.Values;

    /// <summary>True while a unit of the running mission is on its way.</summary>
    public static bool AnyOnWay
    {
        get
        {
            foreach (var group in Groups.Values)
                if (group != null && group.enabled && group.OnWay > 0)
                    return true;
            return false;
        }
    }

    /// <summary>The units on their way (not home, not lost).</summary>
    public int OnWay
    {
        get
        {
            var count = 0;
            foreach (var unit in _units)
                if (!unit.Home && !unit.Lost)
                    count++;
            return count;
        }
    }

    /// <summary>The group the objective <paramref name="id" /> fields, or null.</summary>
    public static EscortGroup? Of(string id) => Groups.TryGetValue(id, out var group) && group != null ? group : null;

    /// <summary>Every group of the running mission.</summary>
    public static IEnumerable<EscortGroup> All => Groups.Values.Where(g => g != null);

    /// <summary>True while units of the running mission are stranded and on their way, so the escort takes no orders.</summary>
    public static bool AnyStranded
    {
        get
        {
            foreach (var group in Groups.Values)
                if (group != null && group.enabled && group._stranded && group.OnWay > 0)
                    return true;
            return false;
        }
    }

    /// <summary>
    ///     True while units of the running mission are stranded, on their way, and assault waves and hunting squads don't go
    ///     for them yet (<see cref="StrandedWaves" />).
    /// </summary>
    public static bool AnyWaiting
    {
        get
        {
            foreach (var group in Groups.Values)
                if (group != null && group.enabled && group._waves.Waiting(group._stranded, group.OnWay))
                    return true;
            return false;
        }
    }

    /// <summary>
    ///     The positions of the units of the running mission that are on their way (not home, not lost) in groups that
    ///     haven't stood down; stranded ones left out when not <paramref name="stranded" />.
    /// </summary>
    public static IEnumerable<Vector2> Standing(bool stranded = true) =>
        Afield().Where(g => stranded || !g._stranded).SelectMany(g => g.Walking().Select(u => u.Position));

    /// <summary>The positions of the stranded units of the running mission that are on their way, in groups that haven't stood down.</summary>
    public static IEnumerable<Vector2> Stranded() => Afield().Where(g => g._stranded).SelectMany(g => g.Walking().Select(u => u.Position));

    /// <summary>
    ///     The positions of the units on their way, in groups that haven't stood down, that assault waves go for: stranded
    ///     ones only once the player's unit has been near them (<see cref="StrandedWaves" />).
    /// </summary>
    public static IEnumerable<Vector2> Assailable() =>
        Afield().Where(g => !g._stranded || g._waves.Drawn).SelectMany(g => g.Walking().Select(u => u.Position));

    // The groups of the running mission that haven't stood down.
    private static IEnumerable<EscortGroup> Afield() => All.Where(g => g.enabled);

    /// <summary>The units of every group with their state, for <c>dump-state</c>.</summary>
    public static string Status() =>
        Groups.Count == 0 || !All.Any() ? "none" : string.Join("; ", All.Select(g => $"{g._id} ({g.Move.ToString().ToLowerInvariant()}{(g.Unnoticed ? ", unnoticed" : "")}{g.ColumnStatus()}): " + string.Join(", ", g._units)));

    // True while the enemy doesn't notice the units: stranded and the player's unit not yet near them.
    private bool Unnoticed => enabled && _waves.Unnoticed(_stranded);

    /// <summary>
    ///     Spawns the units of <paramref name="objective" /> as its terms field them at <paramref name="difficulty" />
    ///     beside <paramref name="near" /> and has them walk to
    ///     <paramref name="destination" />, marked with the icons of <paramref name="look" /> (the objective's type). Units
    ///     stranded at <paramref name="strandedAt" /> hold until its objective is completed. Units that can't be spawned are
    ///     logged and count as lost.
    /// </summary>
    public static EscortGroup Field(ContractObjective objective, int difficulty, ObjectiveTypeData look, Vector2 near, Vector2? destination,
        ObjectiveTarget? strandedAt = null)
    {
        Subscribe();
        foreach (var gone in Groups.Where(g => g.Value == null).Select(g => g.Key).ToList())
            Groups.Remove(gone);
        var group = new GameObject($"MercHavoc escort {objective.Id}").AddComponent<EscortGroup>();
        group._id = objective.Id;
        group._terms = objective.Spec!.Escort!;
        group._fielding = group._terms.Fielded(difficulty);
        group._strandedAt = strandedAt;
        group._stranded = strandedAt != null;
        group.Coming = !group._stranded;
        Groups[objective.Id] = group;
        var route = group._terms.Column ? EscortColumn.Route(EscortPaths.All(), ScenePlaces.ToVector(near)) : null;
        if (route != null)
            destination = route.Count == 0 ? null : new Vector2(route[route.Count - 1].X, route[route.Count - 1].Y);
        if (destination is not { } to)
        {
            MercHavocPlugin.Log.Error(route != null
                ? $"Objective '{objective.Id}': the map has no escort path for a column; the units aren't fielded"
                : $"Objective '{objective.Id}': the map has no {group._terms.Destination.Kind} to escort to; the units aren't fielded");
            return group;
        }

        group._destination = to;
        if (group._stranded && EscortWalk.IsHome(ScenePlaces.ToVector(near), ScenePlaces.ToVector(to)))
            MercHavocPlugin.Log.Warn($"Objective '{objective.Id}': the units are stranded {Vector2.Distance(near, to):0} from their destination, so they are home once released");
        group.MarkDestination(look);
        try
        {
            if (route != null)
                group.SpawnColumn(route);
            else
                group.Spawn(near);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"Objective '{objective.Id}': escorted units of variant '{group._fielding.Variant}' couldn't be spawned", e);
        }

        group.Conceal();
        MercHavocPlugin.Log.Info($"Objective '{objective.Id}': escorting {group._units.Count} of {group._terms.Count} unit(s) " +
                                 $"of '{group._fielding.Variant}' {(group._fielding.Weapons ? "with" : "without")} weapons at difficulty {difficulty} " +
                                 (group._stranded ? $"stranded at '{group._terms.Stranded}' " : "") +
                                 (route != null ? $"as a column along the map's escort path, {ConvoyRoute.Length(route):0} units by {string.Join(", ", route.Select(p => $"({p.X:0}, {p.Y:0})"))}, " : "") +
                                 $"to ({to.x:0}, {to.y:0}), {Vector2.Distance(near, to):0} units away: {string.Join(", ", group._units)}");
        return group;
    }

    /// <summary>Has the units on their way follow (<paramref name="come" />) or wait where they are.</summary>
    public void Order(bool come)
    {
        if (_stranded)
            return;
        Coming = come;
        if (_column != null)
            return;
        foreach (var unit in Walking())
            unit.Vehicle.Command(come ? AiOrder.Follow : AiOrder.Hold);
    }

    /// <summary>Has the units on their way of every standing group follow or wait; returns how many took the order.</summary>
    public static int OrderAll(bool come)
    {
        var taking = 0;
        foreach (var group in All.Where(g => g.enabled && !g._stranded).ToList())
        {
            taking += group.OnWay;
            group.Order(come);
        }

        return taking;
    }

    /// <summary>Adds <paramref name="target" /> to the objectives that count the units, after those added before.</summary>
    public void CountedBy(ObjectiveTarget target)
    {
        if (!_counters.Contains(target))
            _counters.Add(target);
    }

    /// <summary>True when <paramref name="target" /> marks the units: it is the first undecided objective counting them.</summary>
    public bool Marks(ObjectiveTarget target)
    {
        foreach (var counter in _counters)
            if (counter != null && !counter.TargetCompleted && !counter.TargetFailed)
                return counter == target;
        return false;
    }

    private void Spawn(Vector2 near)
    {
        for (var number = 1; number <= _terms.Count; number++)
        {
            var unit = SpawnUnit(number, near, EscortBehaviour.Instance);
            if (_stranded)
            {
                unit.Vehicle.Command(AiOrder.Hold);
                unit.Vehicle.HoldsFire = true;
            }
        }
    }

    // The column's units in its order along the route's first leg, the first ahead, each driven to its goal.
    private void SpawnColumn(IReadOnlyList<Numerics.Vector2> route)
    {
        var start = new Vector2(route[0].X, route[0].Y);
        var ahead = new Vector2(route[1].X, route[1].Y) - start;
        var leg = ahead.magnitude;
        try
        {
            for (var number = 1; number <= _terms.Count; number++)
            {
                var place = start + ahead.normalized * Mathf.Min(leg, ColumnSpacing.Clear * (_terms.Count - number));
                var behaviour = new DrivingBehaviour { Speed = 0f };
                SpawnUnit(number, place, behaviour).Drive = behaviour;
            }
        }
        finally
        {
            _column = new EscortColumn(route, _units.Select(u => ScenePlaces.ToVector(u.Position)).ToList(),
                _units.Select(u => u.Vehicle.TopSpeed * (AiVehicle.BackOffTime + BackOffCoast)).ToList());
        }
    }

    private Escortee SpawnUnit(int number, Vector2 at, IAiBehaviour behaviour)
    {
        if (!AiVehicles.IsAvailable)
            throw new InvalidOperationException($"Feature '{AiVehicles.FeatureName}' is disabled");
        var variant = UnitVariants.Parsed.Find(_fielding.Variant) ?? throw new InvalidOperationException($"No variant '{_fielding.Variant}'");
        var chassis = EnemyVehicles.Chassis(variant);
        var fitted = _fielding.Weapons ? variant.Loadout : variant.Loadout with { Weapons = [], WeaponGroups = [] };
        var name = EscortWalk.Name(variant.ShortName, number, _terms.Count);
        var loadout = UnitLoadouts.Build(UnitVehicles.For(variant, chassis), fitted, GameItems.Load().All);
        loadout.name = $"MercHavoc escorted {name}";
        var goal = new GameObject($"Goal {name}").transform;
        goal.SetParent(transform, false);
        goal.position = at;
        var vehicle = AiVehicles.Spawn(loadout, AiVehicles.FreeSpotNear(at, GroundSpots.Walkable), UnitSide.Player, goal,
            $"MercHavoc escorted {name}", behaviour);
        StartDamaged(vehicle);
        var unit = new Escortee(name, vehicle, goal);
        _units.Add(unit);
        return unit;
    }

    // The pool is sized by the spawn; SetHealth doesn't tell its listeners.
    private void StartDamaged(AiVehicle vehicle)
    {
        if (_terms.Hull == null)
            return;
        var max = vehicle.Status.MaxHealth;
        var current = (float)_terms.StartHealth(max);
        vehicle.Health.SetHealth(max, current);
        vehicle.Health.OnHealthChange.Invoke(max, current);
    }

    // The work the units are stranded at is done: they follow from here.
    private void Release()
    {
        _stranded = false;
        _strandedAt = null;
        Conceal();
        foreach (var unit in Walking())
            unit.Vehicle.HoldsFire = false;
        Order(true);
        MercHavocPlugin.Log.Info($"Objective '{_id}': '{_terms.Stranded}' done at {Time.timeSinceLevelLoad:0}s; {OnWay} unit(s) set off: {string.Join(", ", _units)}");
    }

    private IEnumerable<Escortee> Walking() => _units.Where(u => !u.Home && !u.Lost);

    // The distance from the player's unit to the nearest unit on its way, or null.
    private float? Nearest(Vector2? player)
    {
        if (player is not { } at)
            return null;
        float? nearest = null;
        foreach (var unit in _units)
        {
            if (unit.Home || unit.Lost)
                continue;
            var distance = Vector2.Distance(at, unit.Position);
            if (nearest is not { } n || distance < n)
                nearest = distance;
        }

        return nearest;
    }

    // The destination's tac map marker and radar marker, hidden until a unit is on its way.
    private void MarkDestination(ObjectiveTypeData look)
    {
        var mark = new GameObject("Destination");
        mark.transform.SetParent(transform, false);
        mark.transform.position = _destination;
        if (look.Texture != null)
        {
            _mapMarker = mark.AddComponent<TacMapMarker>();
            _mapMarker.MarkerName = look.Name;
            _mapMarker.LocalizedName = look.LocalizedNameString;
            _mapMarker.MarkerTexture = look.Texture;
            _mapMarker.MarkerColor = DestinationColor;
            _mapMarker.Type = TacMapMarker.MarkerType.MainObjective;
            _mapMarker.Enabled = false;
        }

        if (look.RadarMarkerData == null)
            return;
        _radarData = Instantiate(look.RadarMarkerData);
        _radarData.MarkerColor = DestinationColor;
        _radarData.AlwaysDisplay = true;
        _radarMark = new GameObject("Radar");
        _radarMark.SetActive(false);
        _radarMark.transform.SetParent(mark.transform, false);
        _radarMark.AddComponent<TacRadarMarker>().MarkerData = _radarData;
    }

    private void ShowDestination(bool shown)
    {
        if (_mapMarker != null)
            _mapMarker.Enabled = shown;
        if (_radarMark != null && _radarMark.activeSelf != shown)
            _radarMark.SetActive(shown);
    }

    private void OnDestroy()
    {
        if (_radarData != null)
            Destroy(_radarData);
    }

    private void Update()
    {
        foreach (var unit in _units)
        {
            if (!unit.Lost || unit.Reported)
                continue;
            unit.Reported = true;
            MercHavocPlugin.Log.Info($"Objective '{_id}': {unit.Name} lost at {Time.timeSinceLevelLoad:0}s");
            HudNotices.Show($"{unit.Name} lost");
            Lost?.Invoke(unit.Name);
        }

        var player = PlayerUnit.Position();
        if (_stranded && _strandedAt != null && _strandedAt.TargetCompleted)
            Release();
        if (_stranded)
        {
            if (!_waves.Drawn && _waves.Update(Nearest(player)))
            {
                MercHavocPlugin.Log.Info($"Objective '{_id}': the player's unit is near the stranded units at {Time.timeSinceLevelLoad:0}s; the enemy notices them, and waves and hunters go for them");
                Conceal();
            }
            ShowDestination(false);
            return;
        }

        if (_column != null)
        {
            DriveColumn(_column, player);
            ShowDestination(OnWay > 0);
            return;
        }

        var ahead = player;
        var place = 0;
        var follow = AiTuning.Default.FollowDistance;
        var squadmates = AiVehicles.All.Any(vehicle => vehicle.InSquad && !vehicle.IsDestroyed && !vehicle.IsStoodDown);
        foreach (var unit in _units)
        {
            if (unit.Home || unit.Lost)
                continue;
            if (EscortWalk.IsHome(ScenePlaces.ToVector(unit.Position), ScenePlaces.ToVector(_destination)))
            {
                unit.Arrive();
                MercHavocPlugin.Log.Info($"Objective '{_id}': {unit.Name} home at {Time.timeSinceLevelLoad:0}s, health {unit.Vehicle.Status.HealthFraction:0.00}");
                Arrived?.Invoke(unit.Name);
                continue;
            }

            var distance = EscortWalk.FollowDistance(place++, follow, squadmates, SquadFormation.FileSpacing(follow, unit.Vehicle.Reach));
            var follows = ahead;
            ahead = unit.Position;
            if (follows is not { } leader)
                continue;
            var vehicle = unit.Vehicle;
            var to = EscortWalk.Place(ScenePlaces.ToVector(leader), ScenePlaces.ToVector(unit.Position), distance,
                (from, at) => vehicle.Sees(new Vector2(from.X, from.Y), new Vector2(at.X, at.Y)));
            unit.Goal.position = new Vector2(to.X, to.Y);
            var walking = Coming && Vector2.Distance(unit.Position, leader) > distance + WalkSlack;
            if (unit.Stall.Update(Time.time, ScenePlaces.ToVector(unit.Position), walking, player is { } at ? Vector2.Distance(at, unit.Position) : null))
                Rescue(unit, leader);
        }

        ShowDestination(OnWay > 0);
    }

    // Ten times a second: each unit's way, speed and rescue as the column says (EscortColumn), and those home stand down.
    private void DriveColumn(EscortColumn column, Vector2? player)
    {
        if (Time.time < _nextPace)
            return;
        _nextPace = Time.time + PaceInterval;
        var positions = new Numerics.Vector2?[_units.Count];
        var meetings = new ColumnMeeting[_units.Count];
        for (var i = 0; i < _units.Count; i++)
        {
            var unit = _units[i];
            positions[i] = unit.Home || unit.Lost ? null : ScenePlaces.ToVector(unit.Position);
            meetings[i] = unit.Home ? default : new ColumnMeeting(!unit.Lost && unit.Vehicle.IsEngaged, !unit.Lost && unit.Vehicle.HitsTaken > 0, unit.Lost);
        }

        var drives = column.Update(Time.time, positions, meetings, player is { } at ? ScenePlaces.ToVector(at) : null, Coming);
        if (column.InContact && !_contactLogged)
        {
            _contactLogged = true;
            MercHavocPlugin.Log.Info($"Objective '{_id}': the column is in contact at {Time.timeSinceLevelLoad:0}s; it drives on at {column.Speed:0.#} units/s");
        }

        for (var i = 0; i < _units.Count; i++)
        {
            if (drives[i] is not { } drive)
                continue;
            var unit = _units[i];
            if (drive.Home)
            {
                unit.Arrive();
                MercHavocPlugin.Log.Info($"Objective '{_id}': {unit.Name} home at {Time.timeSinceLevelLoad:0}s, health {unit.Vehicle.Status.HealthFraction:0.00}");
                Arrived?.Invoke(unit.Name);
                continue;
            }

            var destination = new Vector2(drive.Destination.X, drive.Destination.Y);
            unit.Goal.position = destination;
            unit.Drive!.Speed = Mathf.Min(1f, column.Speed / Mathf.Max(unit.Vehicle.TopSpeed, 0.1f)) * drive.Throttle;
            if (!drive.Rescue)
                continue;
            Rescue(unit, destination);
            column.Rescued(i, ScenePlaces.ToVector(unit.Position));
        }
    }

    // ", column x7, in contact" for the status, with the units that are stuck.
    private string ColumnStatus()
    {
        if (_column == null)
            return "";
        var stuck = _units.Where((u, i) => !u.Home && !u.Lost && _column.Stalled(i)).Select(u => u.Name).ToList();
        return $", column at {_column.Speed:0.#} units/s{(_column.InContact ? ", in contact" : "")}{(stuck.Count > 0 ? $", stuck {string.Join(" ", stuck)}" : "")}";
    }

    /// <summary>Moves the unit <paramref name="number" /> (from 1) along its way as if it were stuck; false when it isn't on its way.</summary>
    public bool Nudge(int number)
    {
        if (_column != null)
        {
            var at = number - 1;
            if (at < 0 || at >= _units.Count || _units[at].Home || _units[at].Lost)
                return false;
            var to = _column.Destination(at);
            Rescue(_units[at], new Vector2(to.X, to.Y));
            _column.Rescued(at, ScenePlaces.ToVector(_units[at].Position));
            return true;
        }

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
        ContractRun.Ended += ending =>
        {
            if (ending == ContractEnding.Completed)
                StandDownUncounted();
            else
                StandDownAll();
        };
    }

    // The mission is over: no unit is lost or arrives any more.
    private static void StandDownAll()
    {
        foreach (var group in All.ToList())
            group.StandDown();
    }

    // The mission is completed: the groups no undecided objective counts any more stand down; the others walk on for
    // their bonus objective.
    private static void StandDownUncounted()
    {
        foreach (var group in All.Where(g => !g.Counted).ToList())
            group.StandDown();
    }

    // True while an undecided objective counts the units.
    private bool Counted => _counters.Any(c => c != null && !c.TargetCompleted && !c.TargetFailed);

    private void StandDown()
    {
        foreach (var unit in Walking())
            unit.Vehicle.StandDown();
        ShowDestination(false);
        enabled = false;
        Conceal();
    }

    // Has the enemy notice the units or not, as Unnoticed says.
    private void Conceal()
    {
        var unnoticed = Unnoticed;
        foreach (var unit in _units)
            if (unit.Vehicle != null)
                unit.Vehicle.Unnoticed = unnoticed;
    }

    /// <summary>An escorted unit.</summary>
    internal sealed class Escortee(string name, AiVehicle vehicle, Transform goal)
    {
        public string Name { get; } = name;
        public AiVehicle Vehicle { get; } = vehicle;
        public Transform Goal { get; } = goal;

        /// <summary>How it drives in a column; null in a file.</summary>
        public DrivingBehaviour? Drive { get; set; }

        public EscortStall Stall { get; } = new();
        public bool Home { get; private set; }
        public bool Reported { get; set; }
        public bool Lost => !Home && (Vehicle == null || Vehicle.IsDestroyed || Vehicle.Health.IsDead);
        public Vector2 Position => Vehicle == null ? Goal.position : Vehicle.Position;

        public void Arrive()
        {
            Home = true;
            Vehicle.StandDown();
        }

        public override string ToString() =>
            $"{Name} {(Lost ? "lost" : Home ? "home" : Vehicle.State)} at ({Position.x:0}, {Position.y:0}), health {(Lost ? 0 : Vehicle.Status.HealthFraction):0.00}" +
            (Vehicle != null && Vehicle.HoldsFire ? ", holding fire" : "") + (Vehicle != null && Vehicle.Shots > 0 ? $", shots {Vehicle.Shots}" : "");
    }

    /// <summary>Walks to its goal, its place in the file (<see cref="EscortWalk.Place" />), and never roams.</summary>
    internal sealed class EscortBehaviour : IAiBehaviour
    {
        public static EscortBehaviour Instance { get; } = new();

        public AiTuning Tuning { get; } = AiTuning.Default with { FollowDistance = 0f, RoamRadius = 0f };

        public AiOrder Decide(AiOrder ordered, AiSituation situation) => ordered;
    }
}
