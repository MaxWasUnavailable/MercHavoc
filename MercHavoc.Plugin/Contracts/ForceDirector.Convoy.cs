using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using AI.Units;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Numerics = System.Numerics;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     <see cref="ForceOrder.Convoy" /> and <see cref="ForceOrder.Escort" /> copies: the convoys of the force's columns drive a
///     route, and their escorts keep station around the convoy's lead.
/// </summary>
/// <remarks>
///     <para>
///         The route (<see cref="ConvoyRoute" />) is planned when the first convoy or escort copy is fielded: the longest of
///         the map's escort paths (<see cref="EscortController._escortPoints" />, the waypoints of the game's escort
///         missions, which every mission on the map loads; an escort brought to the contract's site has its path replaced by
///         the one there), else two spawn points of the sectors and wave areas. Convoy and
///         escort copies spawn at the spawn point nearest the route's start; each of their game units gets a
///         <see cref="ColumnBehaviour" /> in place of its own behaviours. Twice a second each convoy unit is sent on to the
///         next route point it hasn't reached (<see cref="RouteProgress" />), and each escort to its slot around the lead of
///         its column's convoy (<see cref="ForceSpawn.Column" />), the first living unit (<see cref="EscortFormation" />).
///     </para>
///     <para>
///         A vehicle is driven by a <see cref="ColumnVehicle" /> toward its goal, which is set to the same places. It leaves
///         out the route points behind where it enters (<see cref="RouteProgress.Join" />). As an escort it stands closer to
///         the lead's line where its slot has no open ground in sight of the lead, and falls in behind the lead where it has
///         none at all. Vehicles drive at most at their spawn's speed factor: ten times a
///         second the convoy's are slowed behind the vehicle ahead (<see cref="ColumnSpacing" />). One that gets nowhere
///         (<see cref="ColumnStall" />) is passed by those behind, is the lead only when every one is stalled, and gives up
///         on the route point it drives to (<see cref="RouteProgress.GiveUp" />).
///     </para>
///     <para>
///         A column is in contact (<see cref="ColumnContact" />) once one of its units, convoy or escort, sees the player's side (a game
///         unit by its own <see cref="UnitDetector.OnTargetSpotted" />, not by the alerts of others; a vehicle once it is
///         engaged), is hit or is destroyed. Its units then do what their spawns say (<see cref="ForceSpawn.OnContact" />):
///         drive faster, take a second way with the rear half (<see cref="ColumnSplit" />,
///         <see cref="ConvoyRoute.SecondWay" />), or, as escorts, hunt. The other half of the escorts that keep station goes
///         with the rear half, and back to the front one once no unit is left there. A unit that gets nowhere on the second way rejoins the
///         route. A unit that enters later only drives faster.
///     </para>
///     <para>
///         A convoy unit that reaches its way's end escapes: it counts as escaped (<see cref="ForceTargets.Escape" />), so
///         destroy objectives counting it fail, and leaves the map without its death or elimination score
///         (<see cref="MapEnemies.Remove(IEnumerable{EnemyUnit})" />). A copy whose units escaped leaves the field for good:
///         it neither counts as destroyed nor respawns. Once a column's convoy has no unit left in the field, its escorts get
///         their own behaviours back and hunt the player's unit. A convoy that can't be routed fails the destroy objectives
///         counting it (<see cref="ForceTargets.Unfieldable" />), with an error, and holds where it spawned.
///     </para>
/// </remarks>
[RequiresMember(typeof(EscortController), nameof(EscortController._escortPoints))]
[RequiresMember(typeof(EliminationScoringHandler), nameof(EliminationScoringHandler._callOnDisable))]
[RequiresMember(typeof(OnDisableAudioPlayer), nameof(OnDisableAudioPlayer._disableClip))]
[RequiresMember(typeof(UnitDetector), nameof(UnitDetector.OnTargetSpotted))]
internal sealed partial class ForceDirector
{
    // Seconds between convoy and escort orders.
    private const float SteerInterval = 0.5f;

    // Seconds between changes to the speed of the convoy's vehicles.
    private const float PaceInterval = 0.1f;

    // The room an escort vehicle's station has.
    private const float StationRoom = 3f;

    // What stands in the way of an escort's station.
    private static readonly ContactFilter2D Terrain = new() { useTriggers = false, useLayerMask = true, layerMask = MapLayers.Impassable };
    private static readonly Collider2D[] StationColliders = new Collider2D[1];
    private static readonly RaycastHit2D[] StationHits = new RaycastHit2D[1];

    /// <summary>Lets every convoy unit of the running contract's force in the field escape now; returns how many did.</summary>
    /// <exception cref="System.InvalidOperationException">No force is in the field.</exception>
    public static int EscapeConvoy()
    {
        if (_field is not { Started: true } field)
            throw new System.InvalidOperationException("No contract force is in the field.");
        return field.EscapeConvoy();
    }

    /// <summary>Brings every column of the running contract's force into contact now; returns how many it did.</summary>
    /// <exception cref="System.InvalidOperationException">No force is in the field.</exception>
    public static int MakeContact()
    {
        if (_field is not { Started: true } field)
            throw new System.InvalidOperationException("No contract force is in the field.");
        return field.MakeContact();
    }

    private static bool InColumn(ForceOrder order) => order is ForceOrder.Convoy or ForceOrder.Escort;

    private sealed partial class Field
    {
        // The force's columns by their names, the unnamed one's empty.
        private readonly Dictionary<string, Convoy> _convoys = new();
        private readonly Dictionary<int, int> _escapedByCopy = new();
        private IReadOnlyList<Numerics.Vector2>? _route;
        private string _routeSource = "";
        private int _escaped;
        private float _nextSteer;
        private float _nextPace;

        // The convoy route, planned the first time it is needed; empty when the convoy can't be routed, which fails the
        // destroy objectives counting it.
        private IReadOnlyList<Numerics.Vector2> Route()
        {
            if (_route != null)
                return _route;

            var paths = Paths();
            var edges = Edges();
            var player = PlayerUnit.Position() is { } position ? ToVector(position) : (Numerics.Vector2?)null;
            _route = ConvoyRoute.Plan(paths, edges, player);
            _routeSource = paths.Any(p => p.Count >= 2) ? "the map's escort path" : "spawn points";
            if (_route.Count > 0)
            {
                _logger.Info($"Force '{Force.Id}': convoy route along {_routeSource}, {_route.Count} point(s), {ConvoyRoute.Length(_route):0} units long, " +
                             $"from {_route[0]} to {_route[_route.Count - 1]}");
                return _route;
            }

            foreach (var spawn in Force.Start.Concat(Force.Reinforcements.Select(r => r.Spawn)).Where(s => s.Order == ForceOrder.Convoy))
                Targets.Unfieldable(spawn);
            _logger.Error($"Force '{Force.Id}': its convoy can't be routed ({paths.Count} escort path(s), {edges.Count} spawn point(s)); " +
                          $"the destroy objectives counting it fail, and it holds where it spawns; {TargetStatus()}");
            return _route;
        }

        // The map's escort paths.
        private static IReadOnlyList<IReadOnlyList<Numerics.Vector2>> Paths() =>
            Object.FindObjectsByType<EscortController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(c => (IReadOnlyList<Numerics.Vector2>)(c._escortPoints ?? []).Where(p => p != null).Select(p => ToVector(p.position)).ToList())
                .ToList();

        // The spawn points of the map's sectors and wave areas.
        private IReadOnlyList<Numerics.Vector2> Edges()
        {
            var (sectors, waves) = Sites();
            return sectors.Concat(waves).Select(s => ToVector(s.Point.transform.position)).ToList();
        }

        // Where a convoy or escort copy spawns: the spawn point nearest the route's start, else spread over the sectors,
        // kept clear of the standing protect sites.
        private Site? RouteStart()
        {
            var route = Route();
            var (sectors, waves) = Sites();
            var all = sectors.Concat(waves).ToList();
            if (route.Count == 0 || all.Count == 0)
                return Site(ForcePlacement.Sectors);
            var player = PlayerUnit.Position() is { } position ? ToVector(position) : new Numerics.Vector2(float.MaxValue, float.MaxValue);
            return all[SpawnSites.Nearest(Positions(all), player, route[0], Guarded())];
        }

        // Gives each unit of a convoy or escort copy its column behaviour and puts it in its column's convoy or among its escorts.
        private void FormColumn(ForceCopy copy, IEnumerable<GameObject> groups)
        {
            if (!InColumn(copy.Spawn.Order))
                return;
            var route = Route();
            var name = copy.Spawn.Column ?? "";
            if (!_convoys.TryGetValue(name, out var convoy))
                _convoys[name] = convoy = new Convoy(name);
            foreach (var unit in groups.SelectMany(EnemyUnits.In))
            {
                var column = Enlist(unit, copy);
                if (convoy.InContact)
                    column.Run();
                if (copy.Spawn.Order == ForceOrder.Convoy)
                {
                    if (route.Count > 0)
                        column.Take(route);
                    convoy.Units.Add(column);
                }
                else
                {
                    convoy.Escorts.Add(column);
                }
            }
        }

        // The unit as one of the column, with what steers it.
        private Column Enlist(EnemyUnit unit, ForceCopy copy)
        {
            if (unit.Vehicle != null && _goals.TryGetValue(unit.Vehicle, out var goal))
                return new Column(unit, copy, null, null, new ColumnVehicle(unit.Vehicle, goal, (float)copy.Spawn.Speed));

            var behaviour = unit.Core == null ? null : ColumnBehaviour.Attach(unit.Core.gameObject, (float)copy.Spawn.Speed);
            var mover = unit.Core == null ? null : unit.Core.GetComponentInParent<Unit>();
            if (behaviour == null)
                Warn(mover == null
                    ? $"Force '{Force.Id}': a unit of squad '{copy.Spawn.Squad}' can't be steered; it fights as its AI does"
                    : $"Force '{Force.Id}': a unit of squad '{copy.Spawn.Squad}' has no state machine; it is steered by its target position");
            return new Column(unit, copy, behaviour, mover, null);
        }

        private void Steer(float now)
        {
            if (_convoys.Count == 0)
                return;
            if (now >= _nextPace)
            {
                _nextPace = now + PaceInterval;
                foreach (var way in _convoys.Values.SelectMany(c => c.Units.GroupBy(u => u.OnSecondWay)).ToList())
                    Pace(way, now);
            }

            if (now < _nextSteer)
                return;
            _nextSteer = now + SteerInterval;

            foreach (var convoy in _convoys.Values)
            {
                CheckContact(convoy);
                foreach (var column in convoy.Units.Where(c => c.Living).ToList())
                    Drive(column, now);
                if (convoy.Gone)
                    ReleaseEscorts(convoy);
                else
                    Escort(convoy);
            }
        }

        // Sends a convoy unit on along its way, or lets it escape at its end.
        private void Drive(Column column, float now)
        {
            if (column.Progress is not { } progress)
            {
                column.Steer(null);
                return;
            }

            progress.Update(ToVector(column.Position));
            if (!progress.Arrived && column.Lost(now))
                GiveUp(column);
            if (column.Progress is { Arrived: false } next)
                column.Steer(ToUnity(next.Destination));
            else
                Escape(column);
        }

        // Sends the escorts to their stations around the lead of their half of the convoy, or of the half that is left.
        private static void Escort(Convoy convoy)
        {
            foreach (var group in convoy.Escorts.Where(e => e.Living && !e.Released).GroupBy(e => e.OnSecondWay))
            {
                if ((convoy.Lead(group.Key) ?? convoy.Lead(!group.Key)) is not { } lead)
                    continue;
                var heading = lead.Progress is { Arrived: false } leading ? ToUnity(leading.Destination) - lead.Position : Vector2.zero;
                var slot = 0;
                foreach (var escort in group)
                    escort.Steer(Station(escort, lead, heading, slot++));
            }
        }

        // Has a column react once it is in contact.
        private void CheckContact(Convoy convoy)
        {
            if (convoy.InContact)
                return;
            var all = convoy.All.ToList();
            if (ColumnContact.MadeBy(all.Select(c => c.Meeting).ToList()) is { } first)
                React(convoy, $"'{all[first].Unit.Name}' {Describe(all[first].Meeting)}");
        }

        private static string Describe(ColumnMeeting meeting) => meeting.Sees ? "sees the player's side" : meeting.Hit ? "is hit" : "is destroyed";

        public int MakeContact()
        {
            var calm = _convoys.Values.Where(c => !c.InContact).ToList();
            calm.ForEach(c => React(c, "by command"));
            return calm.Count;
        }

        // The column's units do what their spawns say from contact on.
        private void React(Convoy convoy, string cause)
        {
            convoy.InContact = true;
            foreach (var column in convoy.All.Where(c => c.Living))
                column.Run();

            var player = PlayerUnit.Position() is { } position ? (Vector2)position : Vector2.zero;
            var hunting = 0;
            foreach (var escorts in convoy.Escorts.Where(e => e.Living && e.OnContact is { Hunt: > 0 }).GroupBy(e => e.OnContact!.Hunt))
            {
                var living = escorts.ToList();
                foreach (var place in ColumnContact.Hunters(living.Select(e => Vector2.Distance(e.Position, player)).ToList(), escorts.Key))
                    hunting += living[place].Release() ? 1 : 0;
            }

            var split = Split(convoy);
            _logger.Info($"Force '{Force.Id}': {convoy.Name} is in contact, {cause}; {hunting} of {convoy.Escorts.Count(e => e.Living)} escort unit(s) hunt, {split}");
        }

        // Sends the rear half of the convoy, as far as its spawns have it split, along a second way, with half the escorts
        // that keep station; returns what came of it.
        private string Split(Convoy convoy)
        {
            var route = Route();
            var living = convoy.Units.Where(c => c.Living && c.Progress != null).ToList();
            float Remaining(Column column) => column.Progress!.Remaining(ToVector(column.Position));
            var rear = ColumnSplit.Rear(living.Select(Remaining).ToList()).Select(i => living[i])
                .Where(c => c.OnContact?.Splits(contract.Difficulty) == true).OrderBy(Remaining).ToList();
            if (rear.Count == 0)
                return "no unit splits off";
            var way = ConvoyRoute.SecondWay(route, Paths(), Edges(), ToVector(rear[0].Position));
            if (way.Count == 0)
                return "there is no second way";

            rear.RemoveAll(c => !ConvoyRoute.CanTake(way, ToVector(c.Position)));
            foreach (var column in rear)
                column.Split(way);
            var station = convoy.Escorts.Where(e => e.Living && !e.Released).ToList();
            foreach (var escort in station.Skip(station.Count - station.Count / 2))
                escort.OnSecondWay = true;
            return $"{rear.Count} of {living.Count} convoy unit(s) split off to {way[way.Count - 1]}";
        }

        // Has a convoy unit that gets nowhere give up on the point it drives to; on the second way it rejoins the route unless
        // it has arrived.
        private void GiveUp(Column column)
        {
            column.Progress!.GiveUp(ToVector(column.Position));
            if (!column.OnSecondWay || column.Progress.Arrived)
                return;
            column.Rejoin(Route());
            _logger.Info($"Force '{Force.Id}': convoy unit '{column.Unit.Name}' gets nowhere on the second way at {column.Position}; it rejoins the route");
        }

        // Where an escort keeps station: its slot, or for a vehicle the first of its stations on open ground in sight of the
        // lead; without one, the lead itself, kept clear of.
        private static Vector2 Station(Column escort, Column lead, Vector2 heading, int slot)
        {
            var at = lead.Position;
            if (escort.Vehicle == null)
                return ToUnity(EscortFormation.Slot(ToVector(at), ToVector(heading), slot));
            return EscortFormation.Stations(ToVector(at), ToVector(heading), slot).Select(ToUnity)
                .Where(s => Open(at, s))
                .Cast<Vector2?>().FirstOrDefault() ?? (Vector2.Distance(escort.Position, at) > ColumnSpacing.Clear ? at : escort.Position);
        }

        // True when a vehicle can stand at the spot, with no terrain between it and the lead.
        private static bool Open(Vector2 lead, Vector2 spot) =>
            GroundSpots.Walkable(spot) && Physics2D.OverlapCircle(spot, StationRoom, Terrain, StationColliders) == 0 &&
            Physics2D.Linecast(lead, spot, Terrain, StationHits) == 0;

        // Sets the speed of the vehicles on one way of a convoy by the vehicles ahead, and has those that get nowhere give up on
        // their point.
        private void Pace(IEnumerable<Column> way, float now)
        {
            var driving = way.Where(c => c.Vehicle != null && c.Living && c.Progress != null).ToList();
            var throttles = ColumnSpacing.Throttles(driving.Select(c => new ColumnUnit(ToVector(c.Position), c.Progress!.Remaining(ToVector(c.Position)), c.Stalled)).ToList());
            for (var i = 0; i < driving.Count; i++)
            {
                var column = driving[i];
                var stalled = column.Stalled;
                if (!column.Vehicle!.Pace(now, throttles[i]))
                    continue;
                GiveUp(column);
                if (!stalled)
                    _logger.Info($"Force '{Force.Id}': convoy unit '{column.Unit.Name}' gets nowhere at {column.Position}; it gives up on the point it drives to");
            }
        }

        // Gives the escorts still holding station their own behaviours back; they hunt from now on.
        private void ReleaseEscorts(Convoy convoy)
        {
            var released = convoy.Escorts.Where(c => c.Living).Count(c => c.Release());
            if (released > 0)
                _logger.Info($"Force '{Force.Id}': no convoy unit of {convoy.Name} is left; {released} escort unit(s) hunt the player's unit");
        }

        public int EscapeConvoy()
        {
            var escaping = _convoys.Values.SelectMany(c => c.Units).Where(c => c.Living).ToList();
            escaping.ForEach(Escape);
            return escaping.Count;
        }

        // Counts the convoy unit as escaped and takes it off the map.
        private void Escape(Column column)
        {
            var id = column.Unit.Id;
            _targetUnits.RemoveAll(u => u.Unit.Id == id);
            var counted = Targets.Escape(id);
            _escaped++;
            column.Escaped = true;
            _escapedByCopy[column.Copy.Id] = (_escapedByCopy.TryGetValue(column.Copy.Id, out var escaped) ? escaped : 0) + 1;
            var name = column.Unit.Name;
            MapEnemies.Remove([column.Unit]);
            _logger.Warn($"Force '{Force.Id}': convoy unit '{name}' escaped at {column.Position}, {_escaped} escaped in all" +
                         (counted ? $"; {TargetStatus()}" : ""));
        }

        // The number of the copy's units that escaped; 0 when none did.
        private int EscapedOf(int copy) => _escapedByCopy.TryGetValue(copy, out var escaped) ? escaped : 0;

        private IEnumerable<string> ConvoyStatus()
        {
            if (_convoys.Count == 0)
                return [];
            var route = _route is { Count: > 0 } r ? $"{r.Count} point(s) along {_routeSource}, {ConvoyRoute.Length(r):0} units" : "none";
            return _convoys.Values.SelectMany(Describe).Prepend($"Convoy: route {route}; {_escaped} escaped");
        }

        private static IEnumerable<string> Describe(Convoy convoy)
        {
            var driving = convoy.Units.Where(c => c.Living).Select(c => c.Progress != null
                ? $"  {c.Unit.Name} {Vector2.Distance(c.Position, ToUnity(c.Progress.End)):0} from the end{(c.OnSecondWay ? " of the second way" : "")}{c.Vehicle?.Describe()}"
                : $"  {c.Unit.Name} holding");
            var escorting = convoy.Escorts.Where(c => c.Living && (c.Vehicle != null || c.Released))
                .Select(c => $"  escort {c.Unit.Name}{c.Vehicle?.Describe()}{(c.Released ? ", hunting" : c.OnSecondWay ? ", second way" : "")}");
            return driving.Concat(escorting)
                .Prepend($"  {convoy.Name}: {convoy.Units.Count(c => c.Living)} of {convoy.Units.Count} unit(s) in the field; " +
                         $"escorts {convoy.Escorts.Count(c => c.Living)} of {convoy.Escorts.Count}{(convoy.InContact ? "; in contact" : "")}");
        }

        private (List<Site> Sectors, List<Site> Waves) Sites()
        {
            var command = Object.FindAnyObjectByType<AICommand>();
            var sectors = command == null ? [] : command._sectors.Where(s => s != null).ToList();
            var sectorSites = sectors.SelectMany(s => s._sectorSpawnPoints.Where(p => p != null).Select(p => new Site(p, s, s.GetInstanceID(), $"sector '{s.name}'"))).ToList();
            var waveSites = Object.FindObjectsByType<WaveSpawnArea>(FindObjectsSortMode.None)
                .SelectMany(a => a._spawnPoints.Where(p => p != null).Select(p => new Site(p, WaveSector(a, p, sectors), a.GetInstanceID(), $"wave area '{a.name}'", a)))
                .ToList();
            return (sectorSites, waveSites);
        }

        private static Vector2 ToUnity(Numerics.Vector2 position) => new(position.X, position.Y);
    }

    // A column: its convoy's units and its escorts.
    private sealed class Convoy(string name)
    {
        public string Name { get; } = name == "" ? "the column" : $"column '{name}'";
        public List<Column> Units { get; } = [];
        public List<Column> Escorts { get; } = [];
        public bool InContact { get; set; }
        public IEnumerable<Column> All => Units.Concat(Escorts);

        // True once convoy units were fielded and none is left in the field.
        public bool Gone => Units.Count > 0 && !Units.Any(c => c.Living);

        // The unit the escorts on a way keep station around: its first, a stalled one only when every one is.
        public Column? Lead(bool onSecondWay)
        {
            var living = Units.Where(c => c.Living && c.OnSecondWay == onSecondWay).ToList();
            return living.FirstOrDefault(c => !c.Stalled) ?? living.FirstOrDefault();
        }
    }

    // A convoy unit or an escort of the copy Copy: steered through its column behaviour, by its target position without one,
    // or as a vehicle.
    private sealed class Column
    {
        private readonly ColumnBehaviour? _behaviour;
        private readonly Unit? _mover;
        private bool _sees;
        private bool _hit;
        private ColumnStall? _stall;

        public Column(EnemyUnit unit, ForceCopy copy, ColumnBehaviour? behaviour, Unit? mover, ColumnVehicle? vehicle)
        {
            Unit = unit;
            Copy = copy;
            Vehicle = vehicle;
            _behaviour = behaviour;
            _mover = mover;
            if (unit.Core != null)
                Watch(unit.Core.gameObject);
        }

        public EnemyUnit Unit { get; }
        public ForceCopy Copy { get; }
        public ColumnVehicle? Vehicle { get; }
        public RouteProgress? Progress { get; private set; }
        public bool OnSecondWay { get; set; }
        public bool Escaped { get; set; }

        // True once the unit has its own behaviour back.
        public bool Released { get; private set; }

        public bool Stalled => Vehicle is { Stalled: true };
        public ContactReaction? OnContact => Copy.Spawn.OnContact;

        // In the field: alive and on an active object (an escaped unit's is switched off).
        public bool Living
        {
            get
            {
                var root = Unit.GameObject;
                return Unit.Alive && root != null && root.activeInHierarchy;
            }
        }

        // What the unit has met so far.
        public ColumnMeeting Meeting
        {
            get
            {
                _sees |= Unit.Vehicle != null && Unit.Vehicle.IsEngaged;
                _hit |= Unit.Vehicle != null && Unit.Vehicle.HitsTaken > 0;
                return new ColumnMeeting(_sees, _hit, !Escaped && !Unit.Alive);
            }
        }

        public Vector2 Position =>
            _behaviour != null ? _behaviour.Position
            : _mover != null && _mover._unitPosition != null ? _mover._unitPosition.transform.position
            : Unit.Position;

        // Puts the unit on the route, a vehicle past the points behind it.
        public void Take(IReadOnlyList<Numerics.Vector2> route)
        {
            Progress = new RouteProgress(route);
            if (Vehicle != null)
                Progress.Join(ScenePlaces.ToVector(Position));
        }

        // Puts the unit on the second way where it is nearest to it; a game unit is watched for getting nowhere on it, as a
        // vehicle always is.
        public void Split(IReadOnlyList<Numerics.Vector2> way)
        {
            Join(way);
            OnSecondWay = true;
            _stall = Vehicle == null ? new ColumnStall(0f) : null;
        }

        // Puts the unit back on the route where it is nearest to it.
        public void Rejoin(IReadOnlyList<Numerics.Vector2> route)
        {
            Join(route);
            OnSecondWay = false;
            _stall = null;
        }

        private void Join(IReadOnlyList<Numerics.Vector2> way)
        {
            Progress = new RouteProgress(way);
            Progress.Join(ScenePlaces.ToVector(Position));
        }

        // True when a game unit gets nowhere on the second way.
        public bool Lost(float now) =>
            _stall != null && _behaviour != null && _stall.Update(now, ScenePlaces.ToVector(Position), _behaviour.DrivingSpeed);

        // Drives at the speed the unit's spawn has in contact.
        public void Run()
        {
            if (OnContact is not { } reaction)
                return;
            var speed = (float)(Copy.Spawn.Speed * reaction.Speed);
            if (Vehicle != null)
                Vehicle.Speed = speed;
            if (_behaviour != null)
                _behaviour.Speed = speed;
        }

        public void Steer(Vector2? destination)
        {
            if (_behaviour != null)
                _behaviour.Destination = destination;
            else if (destination is { } at)
                SendTo(at);
        }

        // Sends a unit without a column behaviour, or with its own behaviour back, to the place.
        public void SendTo(Vector2 place)
        {
            if (Vehicle != null)
                Vehicle.DriveTo(place);
            else if (_mover != null && _mover._unitPosition != null)
                _mover.SetTargetPosition(place);
        }

        // Gives the unit back to its own behaviour; false when it has it already.
        public bool Release()
        {
            if (Released)
                return false;
            Released = true;
            Vehicle?.Release();
            if (_behaviour != null)
                _behaviour.Release();
            return true;
        }

        // Notes when the game unit spots a unit of the player's side itself, and when it is hit.
        private void Watch(GameObject root)
        {
            foreach (var detector in root.GetComponentsInChildren<UnitDetector>(true))
                detector.OnTargetSpotted.AddListener(spotted => _sees |= spotted != null && spotted.layer == UnitSides.PlayerLayer);
            foreach (var part in root.GetComponentsInChildren<HitHandler>(true))
                part.OnHit.AddListener(() => _hit = true);
        }
    }
}
