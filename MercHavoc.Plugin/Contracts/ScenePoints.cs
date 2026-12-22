using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The points of a contract (<see cref="Contract.Points" />) in its loaded mission scene, on the map as it is played. A
///     point off the walkable ground, at a wall or cut off from the player's unit is left out with a warning. They are looked
///     up the first time one is asked for, when the map is turned and the player's unit is there.
/// </summary>
internal sealed class ScenePoints(Contract contract, ILogger logger)
{
    // How far a point must have clear of the map's walls.
    private const float Clearance = 2f;

    // The layer of the map's walls and buildings.
    private const int Walls = 1;

    private Dictionary<string, Vector2>? _places;

    /// <summary>
    ///     Where the point <paramref name="placement" /> names is: the first of the contract's that can be used, or the one of
    ///     its name; null when it can't be used.
    /// </summary>
    public Vector2? At(ForcePlacement placement)
    {
        _places ??= Usable();
        return ContractPoint.At(contract.Points.Where(p => _places.ContainsKey(p.Name)).ToList(), placement) is { } point ? _places[point.Name] : null;
    }

    private Dictionary<string, Vector2> Usable()
    {
        if (contract.Points.Count == 0)
            return [];
        if (MapBounds.Current is not { } map)
            throw new InvalidOperationException("The scene has no camera bounds.");
        Physics2D.SyncTransforms();
        var usable = new Dictionary<string, Vector2>();
        foreach (var point in contract.Points)
        {
            var place = point.Place.On(map, TurnedMap.IsTurned);
            var at = new Vector2(place.X, place.Y);
            var problem = GroundSpots.Refusal(at, Clearance, Walls) ??
                          (PlayerUnit.Position() is { } player && !GroundSpots.Joined(at, player) ? "cut off from the player's unit" : null);
            if (problem == null)
                usable[point.Name] = at;
            else
                logger.Warn($"Contract '{contract.Name}': point '{point.Name}' at ({at.x:0}, {at.y:0}) is left out: {problem}");
        }

        if (usable.Count > 0)
            logger.Info($"Contract '{contract.Name}': points in the order drawn: " + string.Join(", ", usable.Select(p => $"'{p.Key}' ({p.Value.x:0}, {p.Value.y:0})")));
        return usable;
    }
}
