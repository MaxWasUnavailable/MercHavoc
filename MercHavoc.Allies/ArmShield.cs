using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Piloting;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>An arm of a walker.</summary>
/// <param name="Root">The transform its weapons hang below.</param>
/// <param name="Structure">Reads the part of its structure that is left, from 0 to 1.</param>
public sealed record VehicleArm(Transform Root, Func<double> Structure);

/// <summary>
///     Turns the turrets that carry both arms of a walker, its body and its torso, so that its better arm is in front of the other
///     (<see cref="GoodSide" />), as far as every weapon still turns back to the opponent on the mounts between it and them.
/// </summary>
internal sealed class ArmShield
{
    private readonly VehicleArm _left;
    private readonly VehicleArm _right;
    private readonly IReadOnlyList<MountedWeapon> _weapons;
    private readonly Transform _aim;
    private readonly GoodSide _side = new();

    private ArmShield(AiVehicle vehicle, VehicleArm left, VehicleArm right, IReadOnlyList<MountedWeapon> weapons)
    {
        _left = left;
        _right = right;
        _weapons = weapons;
        _aim = new GameObject("AiAim arms").transform;
        _aim.SetParent(vehicle.transform, false);
    }

    /// <summary>How far the body is turned off the opponent, in degrees counter-clockwise.</summary>
    public float Turned { get; private set; }

    /// <summary>
    ///     The shield of a <paramref name="vehicle" /> with <paramref name="arms" /> and <paramref name="weapons" />; null for one
    ///     without an arm on either side of a turret that carries them both.
    /// </summary>
    public static ArmShield? Of(AiVehicle vehicle, IReadOnlyList<VehicleArm> arms, IReadOnlyList<MountedWeapon> weapons)
    {
        if (arms.Count != 2)
            return null;
        var body = arms[0].Root.GetComponentsInParent<TurretHandler>().FirstOrDefault(turret => arms[1].Root.IsChildOf(turret.transform));
        if (body == null)
            return null;
        var sides = arms.Select(arm => body.transform.InverseTransformPoint(arm.Root.position).y).ToList();
        return sides[0] * sides[1] >= 0f ? null : new ArmShield(vehicle, arms[sides[0] > 0f ? 0 : 1], arms[sides[0] > 0f ? 1 : 0], weapons);
    }

    /// <summary>Takes the way to turn as the arms are.</summary>
    public void Step()
    {
        var way = _side.Turn(_left.Structure(), _right.Structure());
        Turned = 0f;
        if (way == 0)
            return;
        var room = GoodSide.Angle;
        foreach (var weapon in _weapons)
            if (weapon.IsActive)
                room = Mathf.Min(room, weapon.TurnsBack(way > 0, CarriesBoth));
        Turned = way * room;
    }

    /// <summary>What <paramref name="turret" /> is aimed at for the vehicle to be turned off <paramref name="aim" />.</summary>
    public Transform Aim(TurretHandler turret, Transform aim)
    {
        if (Turned == 0f || !CarriesBoth(turret))
            return aim;
        var from = turret.transform.position;
        _aim.position = from + Quaternion.Euler(0f, 0f, Turned) * (aim.position - from);
        return _aim;
    }

    private bool CarriesBoth(TurretHandler turret) => _left.Root.IsChildOf(turret.transform) && _right.Root.IsChildOf(turret.transform);
}
