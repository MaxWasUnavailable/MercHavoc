using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Numerics = System.Numerics;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     <see cref="ForceOrder.Convoy" /> and <see cref="ForceOrder.Escort" /> copies: the force's convoy drives a route and
///     its escorts keep station around the convoy's lead.
/// </summary>
/// <remarks>
///     <para>
///         The route (<see cref="ConvoyRoute" />) is planned when the first convoy or escort copy is fielded: the longest of
///         the map's escort paths (<see cref="EscortController._escortPoints" />, the waypoints of the game's escort
///         missions, which every mission on the map loads; an escort brought to the contract's site has its path replaced by
///         the one there), else two spawn points of the sectors and wave areas. Convoy and
///         escort copies spawn at the spawn point nearest the route's start; each of their game units gets a
///         <see cref="ColumnBehaviour" /> in place of its own behaviours. Twice a second each convoy unit is sent on to the
///         next route point it hasn't reached (<see cref="RouteProgress" />), and each escort to its slot around the
///         convoy's lead, its first living unit (<see cref="EscortFormation" />).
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
///         A convoy unit that reaches the route's end escapes: it counts as escaped (<see cref="ForceTargets.Escape" />), so
///         destroy objectives counting it fail, and leaves the map without its death or elimination score
///         (<see cref="MapEnemies.Remove(IEnumerable{EnemyUnit})" />). A copy whose units escaped leaves the field for good:
///         it neither counts as destroyed nor respawns. Once the convoy has no unit left in the field, its escorts get their
///         own behaviours back and hunt the player's unit. A convoy that can't be routed fails the destroy objectives
///         counting it (<see cref="ForceTargets.Unfieldable" />), with an error, and holds where it spawned.
///     </para>
/// </remarks>
[RequiresMember(typeof(EscortController), nameof(EscortController._escortPoints))]
[RequiresMember(typeof(EliminationScoringHandler), nameof(EliminationScoringHandler._callOnDisable))]
[RequiresMember(typeof(OnDisableAudioPlayer), nameof(OnDisableAudioPlayer._disableClip))]
internal sealed partial class ForceDirector
{
    // Seconds between convoy and escort orders.
    private const float SteerInterval = 0.5f;

    // Seconds between changes to the speed of the convoy's vehicles.
    private const float PaceInterval = 0.1f;

    // The room an escort vehicle's station has.
    private const float StationRoom = 3f;

    // What stands in the way of an escort's station.
    private static readonly ContactFilter2D Terrain = new() { useTriggers = false, useLayerMask = true, layerMask = 1 };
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

    private static bool InColumn(ForceOrder order) => order is ForceOrder.Convoy or ForceOrder.Escort;

    private sealed partial class Field
    {
        private readonly List<Column> _convoy = [];
        private readonly List<Column> _escorts = [];
        private readonly Dictionary<int, int> _escapedByCopy = new();
        private IReadOnlyList<Numerics.Vector2>? _route;
        private string _routeSource = "";
        private int _escaped;
        private float _nextSteer;
        private float _nextPace;

        // True once convoy units were fielded and none is left in the field.
        private bool ConvoyGone => _convoy.Count > 0 && !_convoy.Any(c => c.Living);

        // The convoy route, planned the first time it is needed; empty when the convoy can't be routed, which fails the
        // destroy objectives counting it.
        private IReadOnlyList<Numerics.Vector2> Route()
        {
            if (_route != null)
                return _route;

            var paths = Object.FindObjectsByType<EscortController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(c => (IReadOnlyList<Numerics.Vector2>)(c._escortPoints ?? []).Where(p => p != null).Select(p => ToVector(p.position)).ToList())
                .ToList();
            var (sectors, waves) = Sites();
            var edges = sectors.Concat(waves).Select(s => ToVector(s.Point.transform.position)).ToList();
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

        // Gives each unit of a convoy or escort copy its column behaviour and puts it in the convoy or among the escorts.
        private void FormColumn(ForceCopy copy, IEnumerable<GameObject> groups)
        {
            if (!InColumn(copy.Spawn.Order))
                return;
            var route = Route();
            foreach (var unit in groups.SelectMany(EnemyUnits.In))
            {
                var column = Enlist(unit, copy);
                if (copy.Spawn.Order == ForceOrder.Convoy)
                {
                    column.Progress = route.Count == 0 ? null : new RouteProgress(route);
                    if (column.Vehicle != null)
                        column.Progress?.Join(ToVector(column.Position));
                    _convoy.Add(column);
                }
                else
                {
                    _escorts.Add(column);
                }
            }
        }

        // The unit as one of the column, with what steers it.
        private Column Enlist(EnemyUnit unit, ForceCopy copy)
        {
            var speed = (float)copy.Spawn.Speed;
            if (unit.Vehicle != null && _goals.TryGetValue(unit.Vehicle, out var goal))
                return new Column(unit, copy.Id, null, null, new ColumnVehicle(unit.Vehicle, goal, speed));

            var behaviour = unit.Core == null ? null : ColumnBehaviour.Attach(unit.Core.gameObject, speed);
            var mover = unit.Core == null ? null : unit.Core.GetComponent<Unit>();
            if (behaviour == null)
                Warn(mover == null
                    ? $"Force '{Force.Id}': a unit of squad '{copy.Spawn.Squad}' can't be steered; it fights as its AI does"
                    : $"Force '{Force.Id}': a unit of squad '{copy.Spawn.Squad}' has no state machine; it is steered by its target position");
            return new Column(unit, copy.Id, behaviour, mover, null);
        }

        private void Steer(float now)
        {
            if (_convoy.Count + _escorts.Count == 0)
                return;
            Pace(now);
            if (now < _nextSteer)
                return;
            _nextSteer = now + SteerInterval;

            foreach (var column in _convoy.Where(c => c.Living).ToList())
            {
                if (column.Progress is not { } progress)
                {
                    column.Steer(null);
                    continue;
                }

                progress.Update(ToVector(column.Position));
                if (progress.Arrived)
                    Escape(column);
                else
                    column.Steer(ToUnity(progress.Destination));
            }

            var lead = _convoy.FirstOrDefault(c => c.Living && !c.Stalled) ?? _convoy.FirstOrDefault(c => c.Living);
            if (lead == null)
            {
                if (ConvoyGone)
                    ReleaseEscorts();
                return;
            }

            var heading = lead.Progress is { Arrived: false } leading ? ToUnity(leading.Destination) - lead.Position : Vector2.zero;
            var slot = 0;
            foreach (var escort in _escorts.Where(c => c.Living))
                escort.Steer(Station(escort, lead, heading, slot++));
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

        // Sets the speed of the convoy's vehicles by the vehicles ahead, and has those that get nowhere give up on their route
        // point.
        private void Pace(float now)
        {
            if (now < _nextPace)
                return;
            _nextPace = now + PaceInterval;

            var driving = _convoy.Where(c => c.Vehicle != null && c.Living && c.Progress != null).ToList();
            var throttles = ColumnSpacing.Throttles(driving.Select(c => new ColumnUnit(ToVector(c.Position), c.Progress!.Remaining(ToVector(c.Position)), c.Stalled)).ToList());
            for (var i = 0; i < driving.Count; i++)
            {
                var column = driving[i];
                var stalled = column.Stalled;
                if (!column.Vehicle!.Pace(now, throttles[i]))
                    continue;
                column.Progress!.GiveUp(ToVector(column.Position));
                if (!stalled)
                    _logger.Info($"Force '{Force.Id}': convoy unit '{column.Unit.Name}' gets nowhere at {column.Position}; it gives up on its route point");
            }
        }

        // Gives the escorts still holding station their own behaviours back; their copies hunt from now on.
        private void ReleaseEscorts()
        {
            var released = _escorts.Where(c => c.Living).Count(c => c.Release());
            if (released > 0)
                _logger.Info($"Force '{Force.Id}': no convoy unit is left; {released} escort unit(s) hunt the player's unit");
        }

        public int EscapeConvoy()
        {
            var escaping = _convoy.Where(c => c.Living).ToList();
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
            _escapedByCopy[column.Copy] = (_escapedByCopy.TryGetValue(column.Copy, out var escaped) ? escaped : 0) + 1;
            var name = column.Unit.Name;
            MapEnemies.Remove([column.Unit]);
            _logger.Warn($"Force '{Force.Id}': convoy unit '{name}' escaped at the route's end, {_escaped} escaped in all" +
                         (counted ? $"; {TargetStatus()}" : ""));
        }

        // The number of the copy's units that escaped; 0 when none did.
        private int EscapedOf(int copy) => _escapedByCopy.TryGetValue(copy, out var escaped) ? escaped : 0;

        private IEnumerable<string> ConvoyStatus()
        {
            if (_convoy.Count + _escorts.Count == 0)
                return [];
            var route = _route is { Count: > 0 } r ? $"{r.Count} point(s) along {_routeSource}, {ConvoyRoute.Length(r):0} units" : "none";
            var driving = _convoy.Where(c => c.Living).Select(c => c.Progress != null
                ? $"  {c.Unit.Name} {Vector2.Distance(c.Position, ToUnity(_route![_route.Count - 1])):0} from the end{c.Vehicle?.Describe()}"
                : $"  {c.Unit.Name} holding");
            var escorting = _escorts.Where(c => c.Living && c.Vehicle != null).Select(c => $"  escort {c.Unit.Name}{c.Vehicle!.Describe()}");
            return driving.Concat(escorting)
                .Prepend($"Convoy: route {route}; {_convoy.Count(c => c.Living)} of {_convoy.Count} unit(s) in the field, {_escaped} escaped; " +
                         $"escorts {_escorts.Count(c => c.Living)} of {_escorts.Count}{(ConvoyGone ? ", hunting" : "")}");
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

    // A unit of the convoy or an escort, of the copy Copy: steered through its column behaviour, by its target position
    // without one, or as a vehicle.
    private sealed class Column(EnemyUnit unit, int copy, ColumnBehaviour? behaviour, Unit? mover, ColumnVehicle? vehicle)
    {
        public EnemyUnit Unit { get; } = unit;
        public int Copy { get; } = copy;
        public ColumnVehicle? Vehicle { get; } = vehicle;
        public RouteProgress? Progress { get; set; }
        public bool Stalled => Vehicle is { Stalled: true };

        // In the field: alive and on an active object (an escaped unit's is switched off).
        public bool Living
        {
            get
            {
                var root = Unit.GameObject;
                return Unit.Alive && root != null && root.activeInHierarchy;
            }
        }

        public Vector2 Position =>
            behaviour != null ? behaviour.Position
            : mover != null && mover._unitPosition != null ? mover._unitPosition.transform.position
            : Unit.Position;

        public void Steer(Vector2? destination)
        {
            if (behaviour != null)
                behaviour.Destination = destination;
            else if (destination is { } at && mover != null)
                mover.SetTargetPosition(at);
            else if (destination is { } to)
                Vehicle?.DriveTo(to);
        }

        // Gives the unit back to its own behaviour; false when it has it already.
        public bool Release()
        {
            if (Vehicle != null)
                return Vehicle.Release();
            if (behaviour == null || behaviour.Released)
                return false;
            behaviour.Release();
            return true;
        }
    }
}
