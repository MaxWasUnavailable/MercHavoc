using System;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Piloting;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>
///     Moves an AI vehicle that stands in a fight and is under fire (<see cref="UnderFire" />) about its place as its
///     <see cref="PilotingLevel" /> has it: slow shots are dodged (<see cref="Dodge" />) before it steps from side to side
///     (<see cref="Sidestep" />). It keeps within <see cref="Sidestep.Reach" /> of the place its order gives it, or, when it stands
///     further from that than a vehicle that has arrived does, of where it came to stand.
/// </summary>
internal sealed class Footwork(AiVehicle vehicle)
{
    // How far its place may move before the vehicle takes it anew.
    private const float Moved = 1f;

    private readonly Sidestep _sidestep = new(vehicle.Index);
    private readonly UnderFire _fire = new();
    private Vector2? _given;
    private Vector2? _place;

    /// <summary>True while the vehicle keeps to a place, on which hits that push it off don't have it drive back as if on its way there.</summary>
    public bool HasPlace => _place != null;

    /// <summary>What the vehicle does.</summary>
    public PilotingLevel Level { get; set; }

    /// <summary>Takes note of a hit on the vehicle.</summary>
    public void Hit() => _fire.Hit(Time.time);

    /// <summary>
    ///     Where the vehicle goes from <paramref name="position" />, facing an opponent at <paramref name="opponent" /> with its
    ///     order's place at <paramref name="given" /> (null for wherever it stands); null to stand, as it does while it isn't under
    ///     fire. It only goes where it is <paramref name="open" />.
    /// </summary>
    public Vector2? Next(Vector2 position, Vector2? given, Vector2 opponent, Func<Vector2, bool> open)
    {
        if (Level < PilotingLevel.Sidesteps)
            return null;
        var at = AiSquads.Numeric(position);
        var shots = IncomingShots.At(vehicle.Side);
        _fire.See(shots, at, vehicle.Reach, Time.time);
        if (!_fire.Is(Time.time))
        {
            _sidestep.Reset();
            return null;
        }

        if (_place is not { } place || given.HasValue != _given.HasValue || given is { } now && (now - _given!.Value).magnitude > Moved)
        {
            _given = given;
            _place = place = given is { } to && (to - position).magnitude <= PlaceReached.Far ? to : position;
        }

        var centre = AiSquads.Numeric(place);
        _sidestep.Rolls = Level >= PilotingLevel.TurnsGoodSide && !vehicle.HasArms;
        if (Level >= PilotingLevel.Dodges && Dodge.From(shots, at, centre, vehicle.Reach, Open) is { } dodge)
            return AiSquads.Unity(dodge);
        return _sidestep.Next(Time.time, at, AiSquads.Numeric(vehicle.Facing), centre, AiSquads.Numeric(opponent), Open) is { } step ? AiSquads.Unity(step) : null;

        bool Open(System.Numerics.Vector2 point) => open(AiSquads.Unity(point));
    }

    /// <summary>Forgets the vehicle's place, once it drives on or its fight is over.</summary>
    public void Leave()
    {
        _place = null;
        _sidestep.Reset();
    }
}
