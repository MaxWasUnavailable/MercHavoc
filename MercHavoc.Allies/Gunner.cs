using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Gunnery;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>
///     Aims an AI vehicle's weapons as its <see cref="GunnerySkill" /> has it. Every weapon has an aim of its own: ahead of a
///     moving target by the flight of its own shots, and off that by its own drift when a turret carries it. A turret is aimed for
///     one of the weapons it carries (<see cref="TurretGun" />). It fires on a target once its reaction to it is over.
/// </summary>
internal sealed class Gunner
{
    // Vehicles are numbered this far apart as guns, so no two weapons drift alike.
    private const int GunsPerVehicle = 16;

    private readonly int _firstGun;
    private readonly (MountedWeapon Weapon, Transform Aim)[] _aims;
    private readonly Reaction _reaction = new();
    private readonly TargetMotion _motion = new();
    private readonly List<TurretGun> _guns = [];
    private readonly List<Transform> _gunAims = [];

    /// <summary>The gunner of <paramref name="vehicle" />, which carries <paramref name="weapons" />.</summary>
    public Gunner(AiVehicle vehicle, IEnumerable<MountedWeapon> weapons, GunnerySkill skill)
    {
        Skill = skill;
        _firstGun = vehicle.Index * GunsPerVehicle;
        _aims = weapons.Select((weapon, i) =>
        {
            var aim = new GameObject($"AiAim {i}").transform;
            aim.SetParent(vehicle.transform, false);
            return (weapon, aim);
        }).ToArray();
    }

    /// <summary>How well the vehicle's weapons are aimed.</summary>
    public GunnerySkill Skill { get; set; }

    /// <summary>True once the gunner has reacted to the target last seen.</summary>
    public bool IsReady => _reaction.IsOver(Time.time, Skill.Reaction);

    /// <summary>Where the gunner takes <paramref name="target" /> to be, which missiles steer to: off its centre as the aim drifts.</summary>
    public Vector2 PointAt(Vector2 from, Collider2D target) => Drift(_firstGun + GunsPerVehicle - 1, from, target.bounds.center);

    /// <summary>Takes note that <paramref name="target" /> is the target and in sight.</summary>
    public void See(Collider2D target) => _reaction.See(Moving(target).GetInstanceID(), Time.time);

    /// <summary>Aims every weapon at <paramref name="target" />, as it moves since the last frame.</summary>
    public void AimAt(Collider2D target)
    {
        var moving = Moving(target);
        // A body's own position and the time of its physics step: the transform of one without interpolation stands still
        // between steps, which frame by frame reads as several times its speed.
        var body = target.attachedRigidbody;
        _motion.See(moving.GetInstanceID(), AiSquads.Numeric(body != null ? body.position : (Vector2)moving.position), Time.fixedTime);
        for (var i = 0; i < _aims.Length; i++)
        {
            var (weapon, aim) = _aims[i];
            if (!weapon.IsActive)
                continue;
            var ahead = Ahead(weapon, target);
            aim.position = weapon.IsTurreted ? Drift(_firstGun + i, weapon.Handler.transform.position, ahead) : ahead;
        }
    }

    /// <summary>Where <paramref name="weapon" /> is aimed.</summary>
    public Vector2 AimOf(MountedWeapon weapon) => AimPointOf(weapon).position;

    /// <summary>The aim point of <paramref name="weapon" />, which moves with its aim.</summary>
    public Transform AimPointOf(MountedWeapon weapon) => _aims.First(entry => entry.Weapon == weapon).Aim;

    /// <summary>The aim of the weapon <paramref name="turret" /> is aimed for; null for a turret without one.</summary>
    public Transform? AimOf(TurretHandler turret)
    {
        _guns.Clear();
        _gunAims.Clear();
        foreach (var (weapon, aim) in _aims)
        {
            if (!weapon.IsActive || !weapon.IsOn(turret, out var own))
                continue;
            _guns.Add(new TurretGun(own, weapon.Stats.Damage));
            _gunAims.Add(aim);
        }

        return TurretGun.Pick(_guns) is { } best ? _gunAims[best] : null;
    }

    /// <summary>
    ///     Where <paramref name="weapon" />'s shots are meant to meet <paramref name="target" />, as far as the gunner leads it;
    ///     the target's centre where terrain is in the way to that point.
    /// </summary>
    public Vector2 Ahead(MountedWeapon weapon, Collider2D target)
    {
        var center = (Vector2)target.bounds.center;
        if (Skill.Lead <= 0f || !weapon.Flies)
            return center;
        var from = (Vector2)weapon.Handler.transform.position;
        var ahead = AiSquads.Unity(AimAhead.Of(AiSquads.Numeric(from), AiSquads.Numeric(center), _motion.Velocity, Skill.Lead, weapon.FlightTime));
        return Physics2D.Linecast(from, ahead, 1 << AiVehicle.TerrainLayer).collider == null ? ahead : center;
    }

    // The part of the target that moves as a whole, which stands for it whichever of its hitboxes is aimed at.
    private static Transform Moving(Collider2D target) => target.attachedRigidbody != null ? target.attachedRigidbody.transform : target.transform.root;

    private Vector2 Drift(int gun, Vector2 from, Vector2 to) =>
        from + (Vector2)(Quaternion.Euler(0f, 0f, Skill.Wander * AimWander.At(gun, Time.time)) * (to - from));
}
