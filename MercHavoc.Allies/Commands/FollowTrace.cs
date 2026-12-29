using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MercHavoc.Allies.Commands;

/// <summary>
///     The paths of the player and the squad following it in a pathing bench run, sampled every <see cref="Interval" />
///     seconds, for `pathing bench trace`; `tools/pathing-bench/trace.py` measures and draws them.
/// </summary>
internal sealed class FollowTrace
{
    private const float Interval = 0.1f;
    private const int MaxSamples = 4000;

    private readonly StringBuilder _lines = new();
    private float _next;
    private int _samples;

    /// <summary>Starts a trace with a line per vehicle: its chassis, the reach of its hull and its top speed.</summary>
    public FollowTrace(IEnumerable<AiVehicle> vehicles, IEnumerable<string> chassis)
    {
        _lines.Append(FormattableString.Invariant($"player,{PlayerHull.Passer()?.Reach ?? 1f:0.00}"));
        using var names = chassis.GetEnumerator();
        foreach (var vehicle in vehicles)
        {
            names.MoveNext();
            _lines.Append(FormattableString.Invariant($"\nvehicle,{vehicle.Index},{names.Current},{vehicle.Reach:0.00},{vehicle.TopSpeed:0.0},{vehicle.Damping:0.00}"));
        }
    }

    /// <summary>
    ///     Records a line at <paramref name="time" /> when one is due: the time, the player's position and velocity, 1 while it
    ///     is at a stop, the point it aims at, and per vehicle its position, velocity, the way it faces, its place (its own
    ///     position without one), what it keeps, its number in the squad, how it gives way, 1 while it backs off, its stuck
    ///     strikes, the length of its drive input and the hits it has taken.
    /// </summary>
    public void Sample(float time, Rigidbody2D player, bool stopped, IEnumerable<AiVehicle> vehicles)
    {
        if (time < _next || _samples >= MaxSamples)
            return;
        _next = time + Interval;
        _samples++;
        var aim = PlayerAim.Point() ?? player.position;
        _lines.Append(FormattableString.Invariant(
            $"\n{time:0.00},{player.position.x:0.00},{player.position.y:0.00},{player.linearVelocity.x:0.0},{player.linearVelocity.y:0.0},{(stopped ? 1 : 0)},{aim.x:0.0},{aim.y:0.0}"));
        foreach (var vehicle in vehicles)
        {
            var at = vehicle.Position;
            var place = vehicle.HeldPosition?.PlaceOf(vehicle) ?? vehicle.SquadPlace ?? at;
            var facing = Mathf.Atan2(vehicle.Facing.y, vehicle.Facing.x) * Mathf.Rad2Deg;
            _lines.Append(FormattableString.Invariant(
                $"|{at.x:0.00},{at.y:0.00},{vehicle.Velocity.x:0.0},{vehicle.Velocity.y:0.0},{facing:0},{place.x:0.0},{place.y:0.0},{(int)vehicle.SquadSpotKept},{vehicle.SquadNumber},{(int)vehicle.GivingWay},{(vehicle.IsBackingOff ? 1 : 0)},{vehicle.StuckStrikes},{vehicle.DriveInput:0.00},{vehicle.HitsTaken}"));
        }
    }

    public override string ToString() => _lines.ToString();
}
