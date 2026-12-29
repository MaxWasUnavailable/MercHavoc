using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using Pathfinding;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>
///     Finds an AI vehicle's way over the scene's A* graphs. It paths on the grid whose clearance from obstacles fits the
///     vehicle (<see cref="GraphFit" />), as the game's units each path on the grid of their size, and steers at the
///     furthest waypoint ahead that the vehicle can reach in a straight line with the room it needs to turn
///     (<see cref="Shortcut" />) clear of the obstacles of that grid. A vehicle that turns only while moving and gets stuck
///     repeatedly on one way paths on the next wider grid for a while (<see cref="GridFallback" />). A destination the grid
///     doesn't reach is approached as far as it does. Without graphs in the scene it steers straight at the destination.
/// </summary>
internal sealed class AiNavigator
{
    private const float WaypointReached = 2.5f;
    private const float LookAhead = 25f;
    private const float PathInterval = 0.75f;
    private const int FallbackStrikes = 3;
    private const float FallbackTime = 10f;
    private const float SnapInterval = 0.25f;
    private const float ExitInterval = 0.5f;
    private const float ExitReach = 15f;
    private const float SnapMoved = 1f;

    // How far inside the hull's sides the side rays of Gap run.
    private const float SideInset = 0.1f;

    private readonly float _radius;
    private readonly float _halfWidth;
    private readonly bool _turnsInPlace;
    private readonly GridFallback? _fallback;
    private readonly RaycastHit2D[] _hits = new RaycastHit2D[1];
    private readonly RaycastHit2D[] _wide = new RaycastHit2D[8];
    private readonly Collider2D[] _near = new Collider2D[8];
    private float _castRadius;

    private bool _graphChosen;
    private int _fitting;
    private int? _wider;
    private bool _widened;
    private GraphMask _graphMask = GraphMask.everything;
    private ContactFilter2D _obstacles = Filter(1 << 0);
    private string _graph = "all graphs";

    private ABPath? _path;
    private List<Vector3> _waypoints = [];
    private int _waypoint;
    private Vector2 _pathDestination;
    private float _nextPath;

    private Vector2? _exit;
    private float _nextExit;
    private (uint From, uint To)? _exitAreas;
    private string? _pathError;

    private Vector2 _snapFrom;
    private Vector2 _snapped;
    private float _nextSnap;

    /// <summary>
    ///     A navigator for a vehicle that needs <paramref name="radius" /> of room to turn, is <paramref name="halfWidth" />
    ///     wide on either side and turns in place (tanks and walkers) or only while moving (wheeled vehicles).
    /// </summary>
    public AiNavigator(float radius, float halfWidth, bool turnsInPlace)
    {
        _radius = radius;
        _halfWidth = halfWidth;
        _turnsInPlace = turnsInPlace;
        if (!turnsInPlace)
            _fallback = new GridFallback(FallbackStrikes, FallbackTime);
    }

    /// <summary>
    ///     The nearest point to <paramref name="point" /> the vehicle can stand on, for its destination: kept for a moment
    ///     while the destination stays put.
    /// </summary>
    public Vector2 Snap(Vector2 point)
    {
        if (!Ready())
            return point;
        if ((point - _snapFrom).magnitude < SnapMoved && Time.time < _nextSnap)
            return _snapped;

        _snapFrom = point;
        _snapped = Nearest(point);
        _nextSnap = Time.time + SnapInterval;
        return _snapped;
    }

    /// <summary>The nearest point to <paramref name="point" /> the vehicle can stand on, looked up every time.</summary>
    public Vector2 Nearest(Vector2 point)
    {
        if (!Ready())
            return point;
        var constraint = NearestNodeConstraint.Walkable;
        constraint.graphMask = _graphMask;
        var nearest = AstarPath.active.GetNearest(point, constraint);
        return nearest.node == null ? point : nearest.position;
    }

    /// <summary>
    ///     True if the vehicle can stand within <paramref name="slack" /> of <paramref name="point" /> and drive there from
    ///     <paramref name="from" />: the ground there is one with the ground nearest to that.
    /// </summary>
    public bool Reaches(Vector2 from, Vector2 point, float slack)
    {
        if (!Ready())
            return true;
        var constraint = NearestNodeConstraint.Walkable;
        constraint.graphMask = _graphMask;
        var there = AstarPath.active.GetNearest(point, constraint);
        if (there.node == null || ((Vector2)there.position - point).magnitude > slack)
            return false;
        var here = AstarPath.active.GetNearest(from, constraint).node;
        return here != null && here.Area == there.node.Area;
    }

    /// <summary>True if no obstacle stands on the line between the two points.</summary>
    public bool InSight(Vector2 from, Vector2 to) => Physics2D.Linecast(from, to, _obstacles, _hits) == 0;

    /// <summary>
    ///     True if the vehicle's hull fits along the straight way between the two points: no obstacle on the line, and none
    ///     within its half width of it but those the hull would already touch at the start (a wall beside the leader).
    /// </summary>
    public bool Fits(Vector2 from, Vector2 to)
    {
        if (!InSight(from, to))
            return false;
        var way = to - from;
        var count = Physics2D.CircleCast(from, _halfWidth, way.normalized, _obstacles, _wide, way.magnitude);
        for (var i = 0; i < count; i++)
            if (_wide[i].distance > 0f)
                return false;
        return true;
    }

    /// <summary>
    ///     The point to steer at from <paramref name="position" /> on the way to <paramref name="destination" />, or null
    ///     to wait: no path yet and the destination isn't in reach in a straight line, or the path ends short of it.
    /// </summary>
    public Vector2? Next(Vector2 position, Vector2 destination)
    {
        if (!Ready())
            return destination;

        RequestPath(position, destination);
        _castRadius = Shortcut.CastRadius(_radius, _halfWidth, _turnsInPlace, _turnsInPlace ? 0f : Room(position));
        while (_waypoint < _waypoints.Count && ((Vector2)_waypoints[_waypoint] - position).magnitude < WaypointReached)
            _waypoint++;
        while (_waypoint + 1 < _waypoints.Count && ((Vector2)_waypoints[_waypoint + 1] - position).magnitude < LookAhead &&
               Clear(position, _waypoints[_waypoint + 1]))
            _waypoint++;

        if (_waypoint < _waypoints.Count)
            return _waypoints[_waypoint];
        return Clear(position, destination) ? destination : Exit(position, destination);
    }

    /// <summary>Adds the points left on the path, as far as <paramref name="length" /> along them from the last one in <paramref name="way" />.</summary>
    public void Ahead(List<System.Numerics.Vector2> way, float length)
    {
        for (var i = _waypoint; i < _waypoints.Count && length > 0f; i++)
        {
            var next = AiSquads.Numeric(_waypoints[i]);
            length -= System.Numerics.Vector2.Distance(way[^1], next);
            way.Add(next);
        }
    }

    /// <summary>True if the path is one to <paramref name="destination" />, or to within <paramref name="slack" /> of it.</summary>
    public bool LeadsTo(Vector2 destination, float slack) => _waypoints.Count > 0 && _path != null && _path.IsDone() && (destination - _pathDestination).magnitude <= slack;

    /// <summary>Drops the path, so the next step paths again from where the vehicle is.</summary>
    public void Drop()
    {
        _path = null;
        _waypoints.Clear();
        _waypoint = 0;
        _nextPath = 0f;
        _exit = null;
        _nextExit = 0f;
        _exitAreas = null;
    }

    /// <summary>
    ///     Records the vehicle's <paramref name="strikes" />th stuck strike on its way, from which a vehicle that turns only
    ///     while moving falls back to the wider grid.
    /// </summary>
    public void Struck(int strikes) => _fallback?.Strike(Time.time, strikes);

    /// <summary>Ends a fallback to the wider grid, as when the vehicle got where it was going or its way changed.</summary>
    public void ClearFallback() => _fallback?.Reset();

    /// <summary>
    ///     The room beyond the hull's reach from <paramref name="position" /> along <paramref name="direction" /> (a unit
    ///     vector), up to <paramref name="most" />: the shortest of three rays to the grid's obstacles, along the hull's centre
    ///     line and near its sides.
    /// </summary>
    public float Gap(Vector2 position, Vector2 direction, float most)
    {
        var side = new Vector2(-direction.y, direction.x) * Mathf.Max(_halfWidth - SideInset, 0f);
        var reach = _radius + most;
        var nearest = Mathf.Min(Ray(position, direction, reach), Mathf.Min(Ray(position + side, direction, reach), Ray(position - side, direction, reach)));
        return nearest - _radius;
    }

    /// <summary>How far the vehicle's hull reaches from its centre.</summary>
    public float Reach => _radius;

    /// <summary>The graphs the vehicle paths on.</summary>
    public GraphMask Mask => _graphMask;

    /// <summary>The graph the vehicle paths on and its progress along the path.</summary>
    public string Describe() => $"{_graph}{(_widened ? " (fallback)" : "")} for radius {_radius:0.##}, waypoints {_waypoint}/{_waypoints.Count}" +
                                (_pathError != null ? $", path error '{_pathError}'" : "") +
                                (_exitAreas is { } areas ? $", exit from area {areas.From} to {areas.To} {(_exit is { } at ? $"at {at.x:0.#},{at.y:0.#}" : "none")}" : "");

    private bool Ready()
    {
        if (AstarPath.active == null)
            return false;
        if (!_graphChosen)
            ChooseGraph();
        else if (_wider is { } wider && _fallback!.IsActive(Time.time) != _widened)
        {
            _widened = !_widened;
            Use(_widened ? wider : _fitting);
            Drop();
            _nextSnap = 0f;
        }

        return true;
    }

    // Picks once a grid with a clearance is there to pick; until then the vehicle paths on all graphs.
    private void ChooseGraph()
    {
        var clearances = AstarPath.active.graphs.Select(Clearance).ToList();
        if (GraphFit.Pick(clearances, _radius) is not { } index)
            return;

        _graphChosen = true;
        _fitting = index;
        _wider = _fallback == null ? null : GraphFit.Wider(clearances, index);
        Use(index);
    }

    private void Use(int index)
    {
        var grid = (GridGraph)AstarPath.active.graphs[index];
        _graphMask = GraphMask.FromGraph(grid);
        _obstacles = Filter(grid.collision.mask);
        _graph = $"graph {index} '{grid.name}' (clearance {Clearance(grid):0.##})";
    }

    // A grid keeps its walkable nodes this far from the colliders on its collision mask.
    private static float? Clearance(NavGraph? graph) =>
        graph is GridGraph { collision.collisionCheck: true } grid ? grid.collision.diameter * grid.nodeSize / 2f : null;

    private static ContactFilter2D Filter(int layers) => new() { useTriggers = false, useLayerMask = true, layerMask = layers };

    // The distance from the point to the nearest obstacle within the vehicle's reach (and margin); infinite for none.
    private float Room(Vector2 point)
    {
        var count = Physics2D.OverlapCircle(point, _radius + Shortcut.Margin, _obstacles, _near);
        var room = float.PositiveInfinity;
        for (var i = 0; i < count; i++)
            room = Mathf.Min(room, (_near[i].ClosestPoint(point) - point).magnitude);
        return room;
    }

    // Where a vehicle in a part of its grid cut off from the destination's part (a pocket it got into past a passage
    // narrower than the grid's clearance), whose path ends where it stands, steers: the nearest point of the destination's
    // part within ExitReach that it reaches in a straight line with its half width clear, as it got in, of the obstacles
    // it doesn't already touch (Leaves); null for none, or when both are in one part. Looked up every ExitInterval.
    private Vector2? Exit(Vector2 position, Vector2 destination)
    {
        var radius = _halfWidth + Shortcut.Margin;
        if (Time.time < _nextExit)
            return _exit is { } kept && Leaves(position, kept, radius) ? kept : null;
        _nextExit = Time.time + ExitInterval;
        _exit = null;
        _exitAreas = null;
        var constraint = NearestNodeConstraint.Walkable;
        constraint.graphMask = _graphMask;
        var here = AstarPath.active.GetNearest(position, constraint).node;
        var there = AstarPath.active.GetNearest(destination, constraint).node;
        if (here == null || there == null || here.Area == there.Area)
            return null;
        _exitAreas = (here.Area, there.Area);
        constraint.area = (int)there.Area;
        constraint.maxDistance = ExitReach;
        constraint.filter = node => Leaves(position, (Vector3)node.position, radius);
        var exit = AstarPath.active.GetNearest(position, constraint);
        if (exit.node != null)
            _exit = (Vector3)exit.node.position;
        return _exit;
    }

    private float Ray(Vector2 from, Vector2 direction, float most) =>
        Physics2D.Raycast(from, direction, _obstacles, _hits, most) == 0 ? most : _hits[0].distance;

    private bool Clear(Vector2 from, Vector2 to) => Clear(from, to, _castRadius);

    // True if a circle of the radius moves from one point to the other without touching an obstacle, those it touches at
    // the start aside, such as a window's collider on the grid's layers that a vehicle stands beside, and its centre crosses
    // none (a wall it touches is one collider all along).
    private bool Leaves(Vector2 from, Vector2 to, float radius)
    {
        var way = to - from;
        var crossed = Physics2D.Linecast(from, to, _obstacles, _wide);
        for (var i = 0; i < crossed; i++)
            if (_wide[i].distance > 0f)
                return false;
        var count = Physics2D.CircleCast(from, radius, way.normalized, _obstacles, _wide, way.magnitude);
        for (var i = 0; i < count; i++)
            if (_wide[i].distance > 0f)
                return false;
        return true;
    }

    private bool Clear(Vector2 from, Vector2 to, float radius)
    {
        var way = to - from;
        return Physics2D.CircleCast(from, radius, way.normalized, _obstacles, _hits, way.magnitude) == 0;
    }

    private void RequestPath(Vector2 from, Vector2 to)
    {
        if (Time.time < _nextPath)
            return;
        if (_path != null && !_path.IsDone())
            return;
        if (_path != null && (to - _pathDestination).magnitude < 2f && Time.time < _nextPath + 2f)
            return;

        _nextPath = Time.time + PathInterval;
        _pathDestination = to;
        var path = ABPath.Construct(from, to, OnPathComplete);
        path.traversalConstraint.graphMask = _graphMask;
        _path = path;
        AstarPath.StartPath(path);
    }

    private void OnPathComplete(Path path)
    {
        if (path != _path)
            return;
        _waypoints = path.error ? [] : path.vectorPath.ToList();
        _pathError = path.error ? path.errorLog.Split('\n')[0].Trim() : null;
        _waypoint = 0;
    }
}
