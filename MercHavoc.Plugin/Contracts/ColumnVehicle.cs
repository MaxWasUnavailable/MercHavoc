using MercHavoc.Allies;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Drives an enemy-side vehicle in a contract force's convoy or among its escorts (<see cref="ForceOrder.Convoy" />,
///     <see cref="ForceOrder.Escort" />): under a <see cref="DrivingBehaviour" /> in place of its own it follows its goal
///     whatever it meets, until <see cref="Release" />.
/// </summary>
internal sealed class ColumnVehicle
{
    // Seconds of its top speed a vehicle may be off after backing off, AiVehicle.BackOffTime and coasting.
    private const float BackOffReach = AiVehicle.BackOffTime + 0.2f;

    private readonly AiVehicle _vehicle;
    private readonly Transform _goal;
    private readonly IAiBehaviour _own;
    private readonly DrivingBehaviour _driving = new();
    private readonly ColumnStall _stall;
    private float _speed;
    private float _throttle = 1f;

    /// <summary>Takes over <paramref name="vehicle" />, which follows <paramref name="goal" />, driving at <paramref name="speed" /> times its speed.</summary>
    public ColumnVehicle(AiVehicle vehicle, Transform goal, float speed)
    {
        _vehicle = vehicle;
        _goal = goal;
        _own = vehicle.Behaviour;
        _stall = new ColumnStall(vehicle.TopSpeed * BackOffReach);
        Speed = speed;
        vehicle.Behaviour = _driving;
    }

    /// <summary>The factor on the vehicle's speed while nothing is ahead of it.</summary>
    public float Speed
    {
        get => _speed;
        set
        {
            _speed = value;
            Drive();
        }
    }

    /// <summary>Where the vehicle is.</summary>
    public Vector2 Position => _vehicle.Position;

    /// <summary>True while the vehicle gets nowhere.</summary>
    public bool Stalled => _stall.Stalled;

    /// <summary>Sends the vehicle on to <paramref name="destination" />.</summary>
    public void DriveTo(Vector2 destination)
    {
        if (_goal != null)
            _goal.position = destination;
    }

    /// <summary>
    ///     Drives at <paramref name="throttle" /> times its speed, or holds at 0. True when the vehicle gets nowhere and should
    ///     try another way (<see cref="ColumnStall.Update" />).
    /// </summary>
    public bool Pace(float now, float throttle)
    {
        _throttle = throttle;
        Drive();
        return _stall.Update(now, new System.Numerics.Vector2(Position.x, Position.y), _driving.Speed * _vehicle.TopSpeed);
    }

    /// <summary>Gives the vehicle its own behaviour back; false when it has it already.</summary>
    public bool Release()
    {
        if (_vehicle.Behaviour != _driving)
            return false;
        _vehicle.Behaviour = _own;
        _vehicle.Command(_vehicle.Order);
        return true;
    }

    /// <summary>", x0.5, stalled" for the status.</summary>
    public string Describe() => $", x{_driving.Speed:0.##}{(Stalled ? ", stalled" : "")}{(_vehicle.Behaviour == _driving ? "" : ", released")}";

    private void Drive() => _driving.Speed = Mathf.Min(_speed, 1f) * _throttle;
}
