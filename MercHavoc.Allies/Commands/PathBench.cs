using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using AI.Units;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Piloting;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using Pathfinding;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace MercHavoc.Allies.Commands;

/// <summary>
///     Measures how AI vehicles get stuck, for the `pathing bench` debug command. It drives player-side vehicles between
///     random far points of the map (drive), back and forth along a route (route) or an escort path of the map (escort), or
///     drives the player between random points with a squad following (follow), and counts stuck strikes, failed legs, time
///     stopped far from the goal and the squad's lag behind the player, with the context of every strike. It takes the
///     map's own units out and makes the player invulnerable, so a run measures driving only.
/// </summary>
[RequiresMember(typeof(EscortController), nameof(EscortController._escortPoints))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler.ToggleInvulnerable))]
internal sealed class PathBench : MonoBehaviour
{
    public const string Usage =
        "drive <chassis> <n> <legs> <seed> [speed] | route <chassis> <n> <x1> <y1> <x2> <y2> <legs> [speed] | " +
        "escort <chassis> <n> <path> <rounds> [speed] | follow <chassis>[+<chassis>...] <n> <legs> <seed> [stop:<s>] [walk:<speed>] [foe:<x>,<y>[+<x>,<y>...]] [hurt:<part>] [order:<order>] | " +
        "followroute <chassis>[+<chassis>...] <n> <x1> <y1> <x2> <y2> ... [stop:<s>] [walk:<speed>] [foe:<x>,<y>[+<x>,<y>...]] [hurt:<part>] [order:<order>] [take:<shape>] [piloting:<level>] | trace | " +
        "pin <chassis> <x> <y> <degrees> <gx> <gy> [back] [speed] [held] | " + FightBench.Usage + " | room <x> <y> | clear | report | stop";

    private const float ClearInterval = 2f;
    private const float StartDelay = 1.5f;
    private const float LegReached = 6f;
    private const float StandingLogged = 2f;
    private const float StoppedSpeed = 0.5f;
    private const float RestTime = 1f;
    private const float FarFromGoal = 8f;
    private const float Rejoined = 25f;
    private const float Contact = 4.5f;
    private const float PlayerContact = 5f;
    private const float PlayerStop = 20f;
    private const int MaxEvents = 400;
    private const float NearVehicle = 8.5f;
    private const float PinSettle = 0.25f;
    private const float WallSearch = 30f;

    // How far beyond the player's stop the squad takes a position.
    private const float TakeAhead = 15f;

    private const int ObstacleLayers = MapLayers.Impassable | (1 << 1) | (1 << 15) | (1 << 21);
    private const int MaxContacts = 16;
    private const float TrailInterval = 0.25f;
    private const float TrailWindow = 5f;
    private const float CrossAngle = 30f;
    private const float TrailStep = 0.3f;

    private static PathBench? _instance;

    private readonly List<Runner> _runners = [];
    private readonly List<string> _events = [];
    private readonly Dictionary<string, int> _hotspots = new();
    private readonly Dictionary<(int, int), float> _crossedAt = new();
    private string _mode = "";
    private float _started;
    private float _nextClear;
    private Random _random = new(0);
    private Vector2[]? _route;
    private int _legs;
    private Pose? _pin;

    // Follow runs: the player is driven between random points, stopping at each.
    private AiNavigator? _playerNavigator;
    private Rigidbody2D? _player;
    private P_MoveController? _playerMover;
    private Vector2[]? _playerRoute;
    private Vector2 _playerTarget;
    private int _playerLeg;
    private float _playerLegStart;
    private float _pauseUntil;
    private bool _paused;
    private int _playerSkips;
    private Vector2 _playerAnchor;
    private float _playerAnchorTime;
    private bool _done;
    private float _stopTime = PlayerStop;
    private float? _playerWalk;
    private PositionShape? _take;
    private readonly List<AiVehicle> _foes = [];
    private float? _hurt;
    private FollowTrace? _trace;

    /// <summary>Runs a `pathing bench` command line, without the verb.</summary>
    public static string Command(IReadOnlyList<string> args)
    {
        if (!Features.IsEnabled(typeof(PathBench)) || !AiVehicles.IsAvailable)
            throw new CommandException($"Feature '{AiVehicles.FeatureName}' or the pathing bench is disabled");
        var verb = args.Count > 0 ? args[0].ToLowerInvariant() : "report";
        switch (verb)
        {
            case "clear":
                return ClearMap();
            case "fight":
                if (PlayerUnit.Body() == null || AiVehicles.PlayerLoadout == null)
                    throw new CommandException("No player vehicle has spawned in this scene");
                return FightBench.Start(args);
            case "report":
                return FightBench.Running ? FightBench.Report() : _instance == null ? "No bench running" : _instance.Report();
            case "trace":
                return _instance == null || _instance._trace == null ? "No follow run" : _instance._trace.ToString();
            case "room" when args.Count >= 3:
                return Room(new Vector2(Float(args[1]), Float(args[2])));
            case "stop":
                FightBench.Stop();
                if (_instance != null)
                    _instance.Stop();
                return "Bench stopped";
        }

        if (PlayerUnit.Body() == null || AiVehicles.PlayerLoadout == null)
            throw new CommandException("No player vehicle has spawned in this scene");
        var stop = Option(args, "stop:") is { } seconds ? Float(seconds) : PlayerStop;
        var walk = Option(args, "walk:") is { } pace ? Float(pace) : (float?)null;
        var foes = Option(args, "foe:") is { } spots ? spots.Split('+').Select(Point).ToArray() : [];
        var hurt = Option(args, "hurt:") is { } part ? Float(part) : (float?)null;
        var order = AiOrder.Follow;
        if (Option(args, "order:") is { } given && !Enum.TryParse(given, true, out order))
            throw new CommandException($"No order '{given}'");
        PositionShape? take = Option(args, "take:") is { } named ? Enum.TryParse<PositionShape>(named, true, out var shape) ? shape : throw new CommandException($"No shape '{named}'") : null;
        PilotingLevel? piloting = Option(args, "piloting:") is { } level ? (PilotingLevel)Int(level) : null;
        args = args.Where(arg => !arg.Contains(':')).ToList();
        if (args.Count < 5)
            throw new CommandException($"Usage: pathing bench {Usage}");
        var chassis = args[1].Replace('_', ' ');
        foreach (var name in chassis.Split('+'))
            SideCommand.FindVehicle(name);
        switch (verb)
        {
            case "drive":
                Create().StartDrive(chassis, Int(args[2]), Int(args[3]), Int(args[4]), args.Count > 5 ? Float(args[5]) : 1f, null);
                return $"Driving {chassis}";
            case "route" when args.Count >= 8:
                Create().StartDrive(chassis, Int(args[2]), Int(args[7]), 0, args.Count > 8 ? Float(args[8]) : 1f,
                    [new Vector2(Float(args[3]), Float(args[4])), new Vector2(Float(args[5]), Float(args[6]))]);
                return $"Driving {chassis} on the route";
            case "escort":
            {
                var points = EscortPath(Int(args[3]));
                Create().StartDrive(chassis, Int(args[2]), Int(args[4]) * 2 * (points.Length - 1), 0, args.Count > 5 ? Float(args[5]) : 1f, points);
                return $"Driving {chassis} on escort path {args[3]} of {points.Length} points";
            }
            case "follow":
                Create().StartFollow(chassis, Int(args[2]), Int(args[3]), Int(args[4]), null, stop, walk, foes, hurt, order, take);
                return $"{chassis} following the player";
            case "pin" when args.Count >= 7:
            {
                var at = new Vector2(Float(args[2]), Float(args[3]));
                var bench = Create();
                bench._pin = new Pose(at, Float(args[4]), args.Count > 7 ? Float(args[7]) : null,
                    args.Count > 9 && args[9].Equals("held", StringComparison.OrdinalIgnoreCase));
                bench.StartDrive(chassis, 1, 1, 0, args.Count > 8 ? Float(args[8]) : 1f, [at, new Vector2(Float(args[5]), Float(args[6]))]);
                return $"Pinning {chassis} facing {args[4]}";
            }
            case "followroute" when args.Count >= 7 && args.Count % 2 == 1:
            {
                var points = new Vector2[(args.Count - 3) / 2];
                for (var i = 0; i < points.Length; i++)
                    points[i] = new Vector2(Float(args[3 + 2 * i]), Float(args[4 + 2 * i]));
                Create().StartFollow(chassis, Int(args[2]), points.Length - 1, 0, points, stop, walk, foes, hurt, order, take);
                foreach (var runner in _instance!._runners)
                    runner.Vehicle.Piloting = piloting;
                return $"{chassis} following the player on a route of {points.Length} points";
            }
        }

        throw new CommandException($"Usage: pathing bench {Usage}");
    }

    // The value of the argument that starts with the prefix; null without one.
    private static string? Option(IReadOnlyList<string> args, string prefix) =>
        args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?.Substring(prefix.Length);

    private static Vector2 Point(string value)
    {
        var parts = value.Split(',');
        return parts.Length == 2 ? new Vector2(Float(parts[0]), Float(parts[1])) : throw new CommandException($"'{value}' is not a point");
    }

    // The points of the scene's escort path, at least 20 apart.
    private static Vector2[] EscortPath(int index)
    {
        var controllers = Object.FindObjectsByType<EscortController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (index < 0 || index >= controllers.Length)
            throw new CommandException($"No escort path {index}; the scene has {controllers.Length}");
        var points = new List<Vector2>();
        foreach (var point in controllers[index]._escortPoints.Where(t => t != null))
            if (points.Count == 0 || ((Vector2)point.position - points[points.Count - 1]).magnitude >= 20f)
                points.Add(point.position);
        if (points.Count < 2)
            throw new CommandException($"Escort path {index} has fewer than two points");
        return points.ToArray();
    }

    // Takes the map's own units out and makes the player invulnerable.
    internal static string ClearMap()
    {
        var cleared = 0;
        foreach (var brain in Object.FindObjectsByType<UnitBrain>(FindObjectsSortMode.None))
        {
            var root = brain.transform.root.gameObject;
            if (root.layer == UnitSide.Player.Layer() || !root.activeSelf || root.GetComponentInChildren<AiVehicle>() != null)
                continue;
            root.SetActive(false);
            cleared++;
        }

        var player = PlayerUnit.Body();
        var health = player == null ? null : player.transform.root.GetComponentInChildren<HealthHandler>();
        if (health != null)
            health.ToggleInvulnerable(true);
        return $"Took out {cleared} units; player invulnerable: {health != null}";
    }

    private static PathBench Create()
    {
        if (_instance != null)
            _instance.Stop();
        var host = new GameObject("MercHavoc pathing bench") { hideFlags = HideFlags.HideAndDontSave };
        _instance = host.AddComponent<PathBench>();
        return _instance;
    }

    private void Stop()
    {
        foreach (var runner in _runners)
        {
            if (runner.Vehicle != null)
                Destroy(runner.Vehicle.gameObject);
            if (runner.Goal != null)
                Destroy(runner.Goal.gameObject);
        }

        foreach (var foe in _foes)
            Destroy(foe.gameObject);
        if (_foes.Count > 0)
            PlayerAim.Pin(null);

        if (_playerMover != null)
            _playerMover.MoveVector = Vector2.zero;
        _playerNavigator = null;
        if (_instance == this)
            _instance = null;
        Destroy(gameObject);
    }

    private static AiVehicle Spawn(string chassis, Vector2 at, Transform leader, IAiBehaviour? behaviour)
    {
        var loadout = Instantiate(AiVehicles.PlayerLoadout!);
        loadout.name = $"bench {chassis}";
        loadout.SelectedVehicleItem = SideCommand.FindVehicle(chassis);
        loadout.ClearAllModules();
        return AiVehicles.Spawn(loadout, AiVehicles.FreeSpotNear(at), UnitSide.Player, leader, $"bench {chassis}", behaviour);
    }

    private void StartDrive(string chassis, int count, int legs, int seed, float speed, Vector2[]? route)
    {
        _mode = $"{(route == null ? "drive" : "route")} {chassis} x{speed}";
        _random = new Random(seed);
        _legs = legs;
        _route = route;
        _started = Time.time;
        var player = PlayerUnit.Body()!;
        for (var i = 0; i < count; i++)
        {
            var goal = new GameObject("bench goal").transform;
            var at = route == null ? player.position + new Vector2(10f * i - 5f * count, -12f) : route[0] + new Vector2(0f, 8f * i);
            goal.position = at;
            var vehicle = Spawn(chassis, at, goal, new DrivingBehaviour { Speed = speed });
            _runners.Add(new Runner(vehicle, goal, chassis) { Ready = Time.time + StartDelay });
        }
    }

    // With a route, the player starts at its first point and stops at each of the others in turn. The members take the
    // chassis in turn. With a walking speed the player drives no faster. With foes, invulnerable ones hold those points and the
    // player aims at the nearest; they do no harm, or with a part to hurt by deal that part of their damage to the members, whose
    // loss is counted and healed at once. With a shape to take, the members take a position in it beyond each of the player's stops.
    private void StartFollow(string chassis, int count, int legs, int seed, Vector2[]? route, float stop, float? walk, Vector2[] foes, float? hurt, AiOrder order, PositionShape? take)
    {
        _mode = route == null ? $"follow {chassis}" : $"followroute {chassis}";
        _random = new Random(seed);
        _legs = legs;
        _playerRoute = route;
        _started = Time.time;
        _player = PlayerUnit.Body()!;
        if (route != null)
        {
            _player.position = route[0];
            _player.linearVelocity = Vector2.zero;
        }

        _playerMover = _player.transform.root.GetComponentInChildren<P_MoveController>();
        _playerNavigator = new AiNavigator(1f, 0.6f, turnsInPlace: true);
        _stopTime = stop;
        _playerWalk = walk;
        _take = take;
        var names = chassis.Split('+');
        for (var i = 0; i < count; i++)
        {
            var name = names[i % names.Length];
            _runners.Add(new Runner(Spawn(name, (route?[0] ?? _player.position) + new Vector2(8f * i - 4f * count, -12f), _player.transform, null), null, name));
            _runners[i].Vehicle.Health.ToggleInvulnerable(foes.Length > 0 && hurt == null);
            if (order != AiOrder.Follow)
                _runners[i].Vehicle.Command(order);
        }

        _hurt = hurt;
        foreach (var at in foes)
            _foes.Add(FightBench.SpawnFoe("Badger", at, hurt ?? FightBench.FoeDamage));

        _trace = new FollowTrace(_runners.Select(r => r.Vehicle), _runners.Select(r => r.Chassis));
        _pauseUntil = Time.time + 4f;
        _paused = true;
    }

    private void Update()
    {
        if (Time.time >= _nextClear)
        {
            _nextClear = Time.time + ClearInterval;
            ClearMap();
        }

        foreach (var runner in _runners.Where(r => r.Vehicle != null && !r.Vehicle.IsDestroyed))
        {
            CountStrikes(runner);
            TrackSteer(runner);
            if (runner.Goal != null)
                DriveUpdate(runner);
            else if (!_done)
                FollowUpdate(runner);
        }

        if (_foes.Count > 0)
            PlayerAim.Pin(_foes.OrderBy(foe => (foe.Position - PlayerUnit.Body()!.position).sqrMagnitude).First().Position);
        if (_hurt != null && !_done)
            foreach (var runner in _runners.Where(r => r.Vehicle != null && !r.Vehicle.IsDestroyed))
                CountLoss(runner);
        if (_playerNavigator == null || _done)
            return;
        PlayerUpdate();
        _trace?.Sample(Time.time - _started, _player!, _paused, _runners.Select(r => r.Vehicle));
    }

    // Counts what the vehicle has lost since the last frame, and heals it.
    private static void CountLoss(Runner runner)
    {
        var status = runner.Vehicle.Status;
        runner.Lost += status.MaxHealth - status.Health + status.MaxArmor - status.Armor + status.MaxShield - status.Shield;
        runner.Vehicle.Health.SetHealth(status.MaxHealth, status.MaxHealth);
        runner.Vehicle.Health.SetArmor(status.MaxArmor, status.MaxArmor);
        runner.Vehicle.Health.SetShield(status.MaxShield, status.MaxShield);
    }

    // Sets the vehicle facing the pose's heading, its centre the pose's distance (by default its hull's reach and a little)
    // short of the first obstacle along that heading, or for a negative distance that far from the first obstacle behind,
    // or at the pose's point for a distance of 0.
    private void Place(Runner runner, Pose pin)
    {
        var vehicle = runner.Vehicle;
        var back = pin.Back ?? vehicle.Navigation.Reach + 0.05f;
        var heading = Direction(pin.Degrees);
        var toward = back < 0f ? -heading : heading;
        var wall = Cast(vehicle, pin.At, toward, WallSearch);
        var at = wall < WallSearch && back != 0f ? pin.At + toward * (wall - Mathf.Abs(back)) : pin.At;
        vehicle.Teleport(at);
        var body = vehicle.GetComponentInChildren<Rigidbody2D>();
        body.rotation = pin.Degrees;
        body.angularVelocity = 0f;
        if (pin.Held)
            body.constraints = RigidbodyConstraints2D.FreezeAll;
        runner.Pinned = Time.time;
        Event($"pinned at {at.x:0.#},{at.y:0.#} facing {pin.Degrees:0}, room ahead {Cast(vehicle, at, heading, 5f):0.0} behind {Cast(vehicle, at, -heading, 5f):0.0} " +
              $"left {Cast(vehicle, at, Direction(pin.Degrees + 90f), 5f):0.0} right {Cast(vehicle, at, Direction(pin.Degrees - 90f), 5f):0.0}");
    }

    // The way the vehicle steers while it isn't backing off, and the first such way of a pinned vehicle.
    private void TrackSteer(Runner runner)
    {
        var vehicle = runner.Vehicle;
        if (vehicle.IsBackingOff || runner.Mover.MoveVector == Vector2.zero)
            return;
        runner.Steer = runner.Mover.MoveVector;
        if (runner.Pinned is not { } pinned || Time.time < pinned + PinSettle)
            return;
        runner.Pinned = null;
        Event($"t{Time.time - _started:0} [{vehicle.Index}] way {Vector2.SignedAngle(vehicle.Facing, runner.Steer):0} round at the start");
    }

    // A vehicle's strikes since it last got where it was going; a drop means it got there.
    private void CountStrikes(Runner runner)
    {
        var vehicle = runner.Vehicle;
        var strikes = vehicle.StuckStrikes;
        if (strikes > runner.LastStrikes)
        {
            runner.Strikes += strikes - runner.LastStrikes;
            var p = vehicle.Position;
            var key = $"{Mathf.Round(p.x / 10f) * 10f},{Mathf.Round(p.y / 10f) * 10f}";
            _hotspots[key] = _hotspots.TryGetValue(key, out var count) ? count + 1 : 1;
            Event($"t{Time.time - _started:0} [{vehicle.Index}] {runner.Chassis} strike {strikes} at {p.x:0.#},{p.y:0.#} " +
                  $"speed {vehicle.Velocity.magnitude:0.0} facing {Mathf.Atan2(vehicle.Facing.y, vehicle.Facing.x) * Mathf.Rad2Deg:0} " +
                  $"steer {Vector2.SignedAngle(vehicle.Facing, runner.Steer):0} back off {Vector2.SignedAngle(vehicle.Facing, vehicle.BackOffMove):0} " +
                  $"room ahead {Cast(vehicle, p, vehicle.Facing, 5f):0.0} behind {Cast(vehicle, p, -vehicle.Facing, 5f):0.0} " +
                  $"{vehicle.Navigation.Describe()} | {Obstacle(vehicle)} | {Near(vehicle)}");
        }

        runner.LastStrikes = strikes;
    }

    private void DriveUpdate(Runner runner)
    {
        if (!runner.Active && runner.Leg == 0 && Time.time >= runner.Ready)
        {
            if (_pin is { } pin)
                Place(runner, pin);
            NextLeg(runner);
        }
        if (!runner.Active)
            return;

        var p = runner.Vehicle.Position;
        runner.Track(p, Time.deltaTime);
        CountTouches(runner);
        var left = ((Vector2)runner.Goal!.position - p).magnitude;
        var held = runner.Vehicle.IsGoalHeld;
        if (runner.Vehicle.Velocity.magnitude < StoppedSpeed && !runner.Vehicle.IsBackingOff && !held && left > FarFromGoal)
        {
            runner.StoppedFar += Time.deltaTime;
            runner.Standing += Time.deltaTime;
            if (runner.Standing >= StandingLogged && runner.Standing - Time.deltaTime < StandingLogged)
                Event($"STOP t{Time.time - _started:0} [{runner.Vehicle.Index}] {runner.Chassis} at {p.x:0.#},{p.y:0.#} left {left:0} " +
                      $"giving way {runner.Vehicle.GivingWay} | {Obstacle(runner.Vehicle)} | {Near(runner.Vehicle)}");
        }
        else
            runner.Standing = 0f;
        if (left < LegReached || held)
        {
            if (left >= LegReached)
                runner.Held.Add(left);
            runner.Ok++;
            runner.LegTimes.Add(Time.time - runner.LegStart);
            NextLeg(runner);
        }
        else if (Time.time - runner.LegStart > runner.LegLimit)
        {
            runner.Failed++;
            Event($"FAIL t{Time.time - _started:0} [{runner.Vehicle.Index}] {runner.Chassis} leg {runner.Leg} at {p.x:0.#},{p.y:0.#} left {left:0} " +
                  $"goal {runner.Goal.position.x:0},{runner.Goal.position.y:0} {runner.Vehicle.Navigation.Describe()} | {Obstacle(runner.Vehicle)}");
            NextLeg(runner);
        }
    }

    private void FollowUpdate(Runner runner)
    {
        var vehicle = runner.Vehicle;
        var p = vehicle.Position;
        runner.Track(p, Time.deltaTime);
        var lag = (_player!.position - p).magnitude;
        runner.MaxLag = Mathf.Max(runner.MaxLag, lag);
        var gap = _runners.Where(o => o != runner && o.Vehicle != null && !o.Vehicle.IsDestroyed)
            .Select(o => (o.Vehicle.Position - p).magnitude).DefaultIfEmpty(99f).Min();
        runner.MinGap = Mathf.Min(runner.MinGap, gap);
        if (gap < Contact && !runner.InContact)
        {
            runner.Contacts++;
            ContactEvent("CONTACT", vehicle, gap);
        }

        runner.InContact = gap < Contact;
        if (lag < PlayerContact && !runner.InPlayerContact)
        {
            runner.PlayerContacts++;
            ContactEvent("PLAYER-CONTACT", vehicle, lag);
        }

        runner.InPlayerContact = lag < PlayerContact;
        CountTouches(runner);
        if (_paused && !runner.Rested)
            Rest(runner, lag);
        if (Time.time >= runner.NextTrail)
        {
            runner.NextTrail = Time.time + TrailInterval;
            Trail(runner, p);
        }

        if (vehicle.SquadSpotKept == Common.Driving.PlaceKept.File)
            runner.ColumnTime += Time.deltaTime;
        else if (vehicle.SquadSpotKept == Common.Driving.PlaceKept.None)
            runner.LeaderTime += Time.deltaTime;
        if (_paused && runner.RejoinFrom > 0f && lag < Rejoined)
        {
            runner.Rejoins.Add(Time.time - runner.RejoinFrom);
            runner.RejoinFrom = 0f;
        }

        if (vehicle.Velocity.magnitude < StoppedSpeed && !vehicle.IsBackingOff && !vehicle.IsSettled && !vehicle.IsGoalHeld && !(vehicle.HeldPosition != null && vehicle.IsArrived) &&
            lag > Rejoined)
        {
            runner.StoppedFar += Time.deltaTime;
            runner.Standing += Time.deltaTime;
            if (runner.Standing >= StandingLogged && runner.Standing - Time.deltaTime < StandingLogged)
                Event($"STOP t{Time.time - _started:0} [{vehicle.Index}] {runner.Chassis} at {p.x:0.#},{p.y:0.#} lag {lag:0} " +
                      $"giving way {vehicle.GivingWay}, spot {vehicle.SquadSpotKept} | {Obstacle(vehicle)} | {Near(vehicle)}");
        }
        else
            runner.Standing = 0f;
    }

    // Counts a crossing when the vehicle's way since its last trail point crosses, CrossAngle or more off its line, the way another
    // measured vehicle took within the last TrailWindow seconds; once per pair within that window.
    private void Trail(Runner runner, Vector2 p)
    {
        var trail = runner.Trail;
        if (trail.Count > 0 && (p - trail[trail.Count - 1].At).magnitude >= TrailStep)
        {
            var from = trail[trail.Count - 1].At;
            foreach (var other in _runners.Where(o => o != runner && o.Vehicle != null && !o.Vehicle.IsDestroyed))
            {
                var pair = (Mathf.Min(runner.Vehicle.Index, other.Vehicle.Index), Mathf.Max(runner.Vehicle.Index, other.Vehicle.Index));
                if (_crossedAt.TryGetValue(pair, out var at) && Time.time - at < TrailWindow)
                    continue;
                for (var i = 1; i < other.Trail.Count; i++)
                {
                    var (a, b) = (other.Trail[i - 1].At, other.Trail[i].At);
                    if ((b - a).magnitude < TrailStep || !Crosses(from, p, a, b))
                        continue;
                    var angle = Vector2.Angle(p - from, b - a);
                    if (Mathf.Min(angle, 180f - angle) < CrossAngle)
                        continue;
                    _crossedAt[pair] = Time.time;
                    runner.Crossings++;
                    Event($"CROSS t{Time.time - _started:0} [{runner.Vehicle.Index}] over [{other.Vehicle.Index}]'s way of {Time.time - other.Trail[i].Time:0.0}s ago " +
                          $"at {p.x:0.#},{p.y:0.#} angle {angle:0}{(_paused ? " (player stopped)" : "")}");
                    break;
                }
            }
        }

        if (trail.Count == 0 || (p - trail[trail.Count - 1].At).magnitude >= TrailStep)
            trail.Add((Time.time, p));
        trail.RemoveAll(point => Time.time - point.Time > TrailWindow);
    }

    // True if the segments a-b and c-d cross.
    private static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        static float Side(Vector2 o, Vector2 p, Vector2 q) => (p.x - o.x) * (q.y - o.y) - (p.y - o.y) * (q.x - o.x);
        return Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f;
    }

    private void NextLeg(Runner runner)
    {
        if (runner.Leg >= _legs)
        {
            runner.Active = false;
            runner.Goal!.position = runner.Vehicle.Position;
            return;
        }

        Vector2? target;
        float length;
        if (_route != null)
        {
            // Back and forth along the route, starting from its first point.
            var cycle = 2 * (_route.Length - 1);
            var k = (runner.Leg + 1) % cycle;
            target = _route[k < _route.Length ? k : cycle - k];
            length = (target.Value - runner.Vehicle.Position).magnitude * 1.6f;
        }
        else
            target = PickTarget(runner.Vehicle.Position, runner.Vehicle.Navigation.Mask, 80f, 220f, out length);

        runner.Leg++;
        if (target == null)
        {
            runner.Active = false;
            Event($"[{runner.Vehicle.Index}] no target found");
            return;
        }

        runner.Goal!.position = target.Value;
        runner.LegStart = Time.time;
        var top = Mathf.Max(runner.Vehicle.TopSpeed * Mathf.Min(runner.Vehicle.Tuning.Speed, 1f), 2f);
        runner.LegLimit = 15f + 2.5f * length / top;
        runner.PathTotal += length;
        runner.Active = true;
    }

    // A random walkable point of the coarsest grid, min to max away in a straight line, that a path on the mask reaches.
    private Vector2? PickTarget(Vector2 from, GraphMask mask, float min, float max, out float pathLength)
    {
        pathLength = 0f;
        var grid = AstarPath.active.graphs.OfType<GridGraph>().OrderByDescending(g => g.nodeSize).First();
        var constraint = NearestNodeConstraint.Walkable;
        constraint.graphMask = GraphMask.FromGraph(grid);
        for (var attempt = 0; attempt < 80; attempt++)
        {
            var angle = _random.NextDouble() * Math.PI * 2;
            var reach = min + (float)_random.NextDouble() * (max - min);
            var nearest = AstarPath.active.GetNearest(from + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * reach, constraint);
            if (nearest.node == null)
                continue;
            var to = (Vector2)nearest.position;
            var straight = (to - from).magnitude;
            if (straight < min || straight > max)
                continue;
            var path = ABPath.Construct(from, to);
            path.traversalConstraint.graphMask = mask;
            AstarPath.StartPath(path);
            AstarPath.BlockUntilCalculated(path);
            if (path.error || path.vectorPath.Count == 0 || ((Vector2)path.vectorPath[path.vectorPath.Count - 1] - to).magnitude > 4f)
                continue;
            for (var i = 1; i < path.vectorPath.Count; i++)
                pathLength += (path.vectorPath[i] - path.vectorPath[i - 1]).magnitude;
            return to;
        }

        return null;
    }

    // Where a member first comes to rest in a stop, having stood RestTime: how far from its station (-1 without
    // one), with "h" when its goal was held and "g" when it gave way; an event when that is over FarFromGoal.
    private void Rest(Runner runner, float lag)
    {
        var vehicle = runner.Vehicle;
        runner.RestFor = vehicle.Velocity.magnitude < StoppedSpeed && !vehicle.IsBackingOff ? runner.RestFor + Time.deltaTime : 0f;
        if (runner.RestFor < RestTime)
            return;
        runner.Rested = true;
        var p = vehicle.Position;
        var off = vehicle.SquadStation is { } station ? (station - p).magnitude : -1f;
        var giving = vehicle.GivingWay != Common.Driving.Yield.None;
        runner.Rest.Add($"{off:0}{(vehicle.IsGoalHeld ? "h" : "")}{(giving ? "g" : "")}");
        if (off > FarFromGoal)
            Event($"SHORT t{Time.time - _started:0} [{vehicle.Index}] {runner.Chassis} at {p.x:0.#},{p.y:0.#} off {off:0} lag {lag:0} held {vehicle.IsGoalHeld} " +
                  $"giving way {vehicle.GivingWay}, spot {vehicle.SquadSpotKept} | {Near(vehicle)}");
    }

    // Where a member stands as the player sets off from a stop: how far from its place, from the nearest member and from
    // the player, and whether a vehicle standing there held its place.
    private void StopEnd(Runner runner, float lag)
    {
        var vehicle = runner.Vehicle;
        var p = vehicle.Position;
        runner.StopPlayer.Add(lag);
        runner.StopGap.Add(_runners.Where(o => o != runner && o.Vehicle != null && !o.Vehicle.IsDestroyed)
            .Select(o => (o.Vehicle.Position - p).magnitude).DefaultIfEmpty(99f).Min());
        if (vehicle.SquadPlace is { } place)
            runner.StopOff.Add((place - p).magnitude);
        if (vehicle.IsGoalHeld)
            runner.StopHeld++;
    }

    // Drives the player from stop to stop; a stop lasts the run's stop time (PlayerStop seconds unless given), and the player skips a leg it is stuck on.
    // Has the squad take a position beyond the player's next stop, facing on, as the player sets off for it.
    private void TakePosition(Vector2 stop, Vector2 way, PositionShape shape)
    {
        var order = UnitOrder.TakePosition(AiSquads.Numeric(stop + way.normalized * TakeAhead), AiSquads.Numeric(way), shape);
        foreach (var runner in _runners.Where(r => r.Vehicle != null && !r.Vehicle.IsDestroyed))
            runner.Vehicle.Command(order);
    }

    private void PlayerUpdate()
    {
        var p = _player!.position;
        if (_paused)
        {
            if (Time.time < _pauseUntil)
                return;
            _paused = false;
            if (_playerLeg > 0)
                foreach (var runner in _runners.Where(r => r.Vehicle != null && !r.Vehicle.IsDestroyed))
                {
                    var lag = (p - runner.Vehicle.Position).magnitude;
                    StopEnd(runner, lag);
                    runner.LagSum += lag;
                    runner.LagCount++;
                    runner.RejoinFrom = 0f;
                    if (lag <= Rejoined)
                        continue;
                    runner.Late++;
                    Event($"LATE t{Time.time - _started:0} [{runner.Vehicle.Index}] {runner.Chassis} leg {_playerLeg} at " +
                          $"{runner.Vehicle.Position.x:0.#},{runner.Vehicle.Position.y:0.#} lag {lag:0} player {p.x:0},{p.y:0} " +
                          $"{runner.Vehicle.Navigation.Describe()} | {Obstacle(runner.Vehicle)}");
                }

            var target = _playerLeg >= _legs ? null : _playerRoute != null ? _playerRoute[_playerLeg + 1] : PickTarget(p, _playerNavigator!.Mask, 60f, 160f, out _);
            if (target == null)
            {
                _done = true;
                return;
            }

            _playerTarget = target.Value;
            _playerLeg++;
            if (_take is { } shape && target.Value != p)
                TakePosition(target.Value, target.Value - p, shape);
            _playerLegStart = Time.time;
            _playerAnchor = p;
            _playerAnchorTime = Time.time;
            return;
        }

        if ((p - _playerAnchor).magnitude > 1.5f)
        {
            _playerAnchor = p;
            _playerAnchorTime = Time.time;
        }

        var stuck = Time.time - _playerAnchorTime > 3f || Time.time - _playerLegStart > 60f;
        if ((p - _playerTarget).magnitude >= 4f && !stuck)
            return;
        if (stuck)
        {
            _playerSkips++;
            Event($"PLAYER-STUCK t{Time.time - _started:0} leg {_playerLeg} at {p.x:0.#},{p.y:0.#}");
        }

        _paused = true;
        _pauseUntil = Time.time + _stopTime;
        foreach (var runner in _runners)
        {
            runner.RejoinFrom = Time.time;
            runner.Rested = false;
            runner.RestFor = 0f;
        }
    }

    // The player's controller reads its input every frame, so the move is written on both of the frame's steps.
    private void FixedUpdate() => SteerPlayer();

    private void LateUpdate() => SteerPlayer();

    private void SteerPlayer()
    {
        if (_playerNavigator == null || _player == null || _playerMover == null)
            return;
        _playerMover.ControllerInput = true;
        if (_done || _paused)
        {
            _playerMover.MoveVector = Vector2.zero;
            return;
        }

        var p = _player.position;
        var next = _playerNavigator.Next(p, _playerTarget);
        _playerMover.MoveVector = next == null || _player.linearVelocity.magnitude > _playerWalk ? Vector2.zero : (next.Value - p).normalized;
    }

    private void ContactEvent(string kind, AiVehicle vehicle, float gap)
    {
        var p = vehicle.Position;
        var player = _player!;
        Event($"{kind} t{Time.time - _started:0} [{vehicle.Index}] at {p.x:0.#},{p.y:0.#} gap {gap:0.0} speed {vehicle.Velocity.magnitude:0.0} " +
              $"player speed {player.linearVelocity.magnitude:0.0}{(_paused ? " (player stopped)" : "")}, spot {vehicle.SquadSpotKept}" +
              $"{(vehicle.SquadStation is { } station ? $" off {(station - p).magnitude:0}" : "")}, giving way {vehicle.GivingWay} | {Near(vehicle)}");
    }

    // Hull contacts that start with another measured vehicle or the player.
    private void CountTouches(Runner runner)
    {
        var count = runner.Body.GetContacts(runner.ContactBuffer);
        var touching = new HashSet<Rigidbody2D>();
        for (var i = 0; i < count; i++)
        {
            var other = runner.ContactBuffer[i].rigidbody;
            if (other == null || other == runner.Body || !touching.Add(other) || runner.Touching.Contains(other))
                continue;
            if (other == PlayerUnit.Body())
                runner.PlayerTouches++;
            else if (_runners.Any(r => r.Body == other))
                runner.Touches++;
        }

        runner.Touching.Clear();
        runner.Touching.UnionWith(touching);
    }

    private void Event(string line)
    {
        if (_events.Count < MaxEvents)
            _events.Add(line);
    }

    // The nearest solid collider within 5 that isn't the vehicle's own.
    private static string Obstacle(AiVehicle vehicle)
    {
        var p = vehicle.Position;
        var nearest = Physics2D.OverlapCircleAll(p, 5f, ObstacleLayers)
            .Where(c => !c.isTrigger && !c.transform.IsChildOf(vehicle.transform))
            .OrderBy(c => (c.ClosestPoint(p) - p).magnitude)
            .FirstOrDefault();
        if (nearest == null)
            return "no obstacle within 5";
        var name = (nearest.transform.parent == null ? "" : nearest.transform.parent.name + "/") + nearest.name;
        return $"obstacle {name} layer {nearest.gameObject.layer} at {(nearest.ClosestPoint(p) - p).magnitude:0.0}";
    }

    // The distance along the direction from the point to the first solid collider that isn't the vehicle's own, up to the most.
    private static float Cast(AiVehicle vehicle, Vector2 from, Vector2 direction, float most)
    {
        var hits = Physics2D.RaycastAll(from, direction, most, ObstacleLayers);
        return hits.Where(h => !h.collider.isTrigger && !h.collider.transform.IsChildOf(vehicle.transform))
            .Select(h => h.distance).DefaultIfEmpty(most).Min();
    }

    // The distance from the point to the first solid collider every 22.5 degrees round from east, up to 15.
    private static string Room(Vector2 point)
    {
        var room = Enumerable.Range(0, 16).Select(i => i * 22.5f).Select(degrees =>
            Physics2D.RaycastAll(point, Direction(degrees), 15f, ObstacleLayers).Where(h => !h.collider.isTrigger).Select(h => h.distance).DefaultIfEmpty(15f).Min());
        return $"room at {point.x:0.#},{point.y:0.#} from east round: {string.Join(" ", room.Select(r => r.ToString("0.0", CultureInfo.InvariantCulture)))}";
    }

    private static Vector2 Direction(float degrees) => new(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

    // The other AI vehicles and the player within touching distance of the largest hulls.
    private static string Near(AiVehicle vehicle)
    {
        var p = vehicle.Position;
        var others = AiVehicles.All.Where(o => o != vehicle && !o.IsDestroyed).Select(o => (distance: (o.Position - p).magnitude, name: $"ai{o.Index}")).ToList();
        var player = PlayerUnit.Body();
        if (player != null)
            others.Add(((player.position - p).magnitude, "player"));
        var near = others.Where(o => o.distance < NearVehicle).OrderBy(o => o.distance).ToList();
        return near.Count == 0 ? $"no vehicle within {NearVehicle}" : string.Join(" ", near.Select(o => $"{o.name} at {o.distance:0.0}"));
    }

    private string Report()
    {
        var done = _playerNavigator != null ? _done : _runners.All(r => !r.Active && r.Leg > 0);
        var report = new StringBuilder($"mode {_mode}, {(Time.time - _started) / 60f:0.0} min, player skips {_playerSkips}, player reach {PlayerHull.Passer()?.Reach:0.##}, done {done}\n");
        foreach (var r in _runners)
        {
            var minutes = Mathf.Max(r.Elapsed / 60f, 0.01f);
            report.Append($"[{(r.Vehicle == null ? -1 : r.Vehicle.Index)}] {r.Chassis}: legs ok {r.Ok} failed {r.Failed} of {r.Leg}, " +
                          $"held {r.Held.Count} at [{string.Join(" ", r.Held.Select(x => x.ToString("0", CultureInfo.InvariantCulture)))}], " +
                          $"strikes {r.Strikes} ({r.Strikes / minutes:0.0}/min), stopped-far {r.StoppedFar:0}s, " +
                          $"rejoined [{string.Join(" ", r.Rejoins.Select(x => x.ToString("0", CultureInfo.InvariantCulture)))}], " +
                          $"not in 20s {r.Late}/{r.LagCount}, mean lag {(r.LagCount == 0 ? 0 : r.LagSum / r.LagCount):0}, max lag {r.MaxLag:0}, " +
                          $"min gap {r.MinGap:0.0}, contacts {r.Contacts} player {r.PlayerContacts}, touches {r.Touches} player {r.PlayerTouches}, driven {r.Driven:0} path {r.PathTotal:0}, " +
                          $"crossings {r.Crossings}, column {r.ColumnTime:0}s leader {r.LeaderTime:0}s, stop off [{Join(r.StopOff)}] gap [{Join(r.StopGap)}] player [{Join(r.StopPlayer)}] held {r.StopHeld}, rest [{string.Join(" ", r.Rest)}], " +
                          $"{(_hurt == null ? "" : FormattableString.Invariant($"lost {r.Lost:0} hits {r.Vehicle.HitsTaken} shots {r.Vehicle.Shots}, "))}leg s [{string.Join(" ", r.LegTimes.Select(x => x.ToString("0", CultureInfo.InvariantCulture)))}], active {r.Active}, " +
                          $"{(r.Vehicle == null ? "gone" : r.Vehicle.Navigation.Describe())}, destroyed {r.Vehicle != null && r.Vehicle.IsDestroyed}\n");
        }

        report.Append("hotspots: " + string.Join(" ", _hotspots.OrderByDescending(h => h.Value).Take(12).Select(h => $"({h.Key})x{h.Value}")));
        foreach (var line in _events)
            report.Append('\n').Append(line);
        return report.ToString();
    }

    private static string Join(IEnumerable<float> values) => string.Join(" ", values.Select(x => x.ToString("0", CultureInfo.InvariantCulture)));

    private static int Int(string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) ? result : throw new CommandException($"'{value}' is not a number");

    private static float Float(string value) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ? result : throw new CommandException($"'{value}' is not a number");

    // Where a pinned vehicle starts: facing Degrees, Back short of the first obstacle that way from At (null: its reach;
    // negative: from the first obstacle behind; 0: at At), held in place if Held.
    private readonly record struct Pose(Vector2 At, float Degrees, float? Back, bool Held);

    // One measured vehicle and what was counted for it.
    private sealed class Runner(AiVehicle vehicle, Transform? goal, string chassis)
    {
        public readonly AiVehicle Vehicle = vehicle;
        public readonly P_MoveController Mover = vehicle.GetComponentInChildren<P_MoveController>();
        public Vector2 Steer;
        public float? Pinned;
        public readonly Rigidbody2D Body = vehicle.GetComponentInChildren<Rigidbody2D>();
        public readonly ContactPoint2D[] ContactBuffer = new ContactPoint2D[MaxContacts];
        public readonly HashSet<Rigidbody2D> Touching = [];
        public readonly Transform? Goal = goal;
        public readonly string Chassis = chassis;
        public readonly List<float> LegTimes = [];
        public readonly List<float> Held = [];
        public readonly List<float> Rejoins = [];
        public readonly List<(float Time, Vector2 At)> Trail = [];
        public readonly List<float> StopOff = [];
        public readonly List<float> StopGap = [];
        public readonly List<float> StopPlayer = [];
        public float NextTrail, ColumnTime, LeaderTime;
        public readonly List<string> Rest = [];
        public int Crossings, StopHeld;
        public float RestFor;
        public bool Rested;
        public float Ready;
        public bool Active;
        public int Leg, Ok, Failed, Strikes, LastStrikes, Late, LagCount, Contacts, PlayerContacts, Touches, PlayerTouches;
        public bool InContact, InPlayerContact;
        public float Standing;
        public float LegStart, LegLimit, PathTotal, Driven, Elapsed, StoppedFar, LagSum, MaxLag, RejoinFrom, Lost;
        public float MinGap = 99f;
        private Vector2? _last;

        public void Track(Vector2 position, float deltaTime)
        {
            if (_last is { } last)
                Driven += (position - last).magnitude;
            _last = position;
            Elapsed += deltaTime;
        }
    }
}
