using System.Collections.Generic;
using System.Linq;
using Pathfinding;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>
///     The way <paramref name="vehicle" /> has ahead of it to a place, to show it: the path it drives to its goal, and from there on
///     to the place, which the goal can be short of while it goes round its leader or flanks. What its own path doesn't cover is
///     a path of the same grid, found over the next frames; until then the last one found stands in for it.
/// </summary>
public sealed class AiRoute(AiVehicle vehicle)
{
    // How far apart two points can be and still count as one.
    private const float Near = 3f;

    private const float PathInterval = 0.25f;

    private List<Vector2> _rest = [];
    private (Vector2 From, Vector2 To)? _asked;
    private ABPath? _path;
    private float _nextPath;

    /// <summary>Puts the way to <paramref name="place" /> into <paramref name="way" />, from where the vehicle is.</summary>
    public void Read(Vector2 place, List<Numerics.Vector2> way)
    {
        way.Clear();
        var from = vehicle.Position;
        way.Add(AiSquads.Numeric(from));
        if (vehicle.Goal is { } goal && vehicle.Navigation.LeadsTo(goal, Near))
        {
            vehicle.Navigation.Ahead(way, float.PositiveInfinity);
            from = goal;
            way.Add(AiSquads.Numeric(from));
        }

        if ((place - from).magnitude > Near && !vehicle.Navigation.InSight(from, place))
            AddRest(from, place, way);
        way.Add(AiSquads.Numeric(place));
    }

    // The vehicle has moved on since the path was found, so it is joined where it is nearest.
    private void AddRest(Vector2 from, Vector2 place, List<Numerics.Vector2> way)
    {
        Ask(from, place);
        if (_asked is not { } asked || (asked.To - place).magnitude > Near || _rest.Count == 0)
            return;
        var nearest = 0;
        for (var i = 1; i < _rest.Count; i++)
            if ((_rest[i] - from).sqrMagnitude < (_rest[nearest] - from).sqrMagnitude)
                nearest = i;
        for (var i = nearest; i < _rest.Count; i++)
            way.Add(AiSquads.Numeric(_rest[i]));
    }

    private void Ask(Vector2 from, Vector2 to)
    {
        if (AstarPath.active == null || Time.unscaledTime < _nextPath || _path != null && !_path.IsDone())
            return;
        if (_asked is { } asked && (asked.From - from).magnitude <= Near && (asked.To - to).magnitude <= Near)
            return;
        _nextPath = Time.unscaledTime + PathInterval;
        if (_asked is { } last && (last.To - to).magnitude > Near)
            _rest = [];
        _asked = (from, to);
        var path = ABPath.Construct(from, to, OnPathComplete);
        path.traversalConstraint.graphMask = vehicle.Navigation.Mask;
        _path = path;
        AstarPath.StartPath(path);
    }

    private void OnPathComplete(Path path)
    {
        if (path == _path)
            _rest = path.error ? [] : path.vectorPath.Select(point => (Vector2)point).ToList();
    }
}
