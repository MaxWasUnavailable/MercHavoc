using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Tactics;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>Carries out the <see cref="DrivingHabit" /> of an AI vehicle's pilot.</summary>
internal sealed class Habitual(AiVehicle vehicle, DrivingHabit habit)
{
    private readonly LostTarget _lost = new();
    private Collider2D? _seen;

    /// <summary>What the pilot does.</summary>
    public DrivingHabit Habit => habit;

    /// <summary>
    ///     The hitbox the pilot would fire on next, of those <paramref name="within" /> the vehicle's detection radius, nearest
    ///     first, that it <paramref name="sees" />; null for one without a wish, or while an opponent has walked up to the vehicle
    ///     (Common's <see cref="TargetKept" />).
    /// </summary>
    public Collider2D? Wanted(Collider2D nearest, IReadOnlyList<Collider2D> within, Func<Collider2D, bool> sees)
    {
        var wanted = habit switch
        {
            FollowsFire when PlayerFire.Opponent is { } opponent => within.FirstOrDefault(hitbox => Tactician.OpponentOf(hitbox) == opponent && sees(hitbox)),
            PicksToughest => ToughestOf(within.Where(sees).ToList()),
            _ => null
        };
        return wanted != null && TargetKept.Keeps(From(wanted), From(nearest)) ? wanted : null;
    }

    /// <summary>Takes note of the vehicle's target in sight, or of none.</summary>
    public void Look(Collider2D? target)
    {
        if (target != null)
            _lost.See(AiSquads.Numeric(target.bounds.center), Time.time);
        // A target that is gone rather than out of sight has no collider left to hit.
        else if (_seen == null || !_seen.isActiveAndEnabled)
            _lost.Forget();
        if (target != null)
            _seen = target;
    }

    /// <summary>Where the pilot fires on without an opponent in sight; null for nowhere.</summary>
    public Vector2? FiresAt => habit is FiresOn { Seconds: var seconds } && _lost.At(Time.time, seconds) is { } at ? AiSquads.Unity(at) : null;

    /// <summary>The way the pilot aims while there is no opponent, away from the front of their squad; null for as it is.</summary>
    public Vector2? IdleWay => habit is WatchesRear && AiSquads.Of(vehicle) is { } squad ? -AiSquads.Unity(squad.Front.Facing) : null;

    private Collider2D? ToughestOf(IReadOnlyList<Collider2D> seen)
    {
        var units = seen.GroupBy(Tactician.OpponentOf).Select(unit => unit.First()).ToList();
        return Toughest.Of(units.Select(hitbox => (Tactician.HealthOf(hitbox).Full, From(hitbox))).ToList()) is { } at ? units[at] : null;
    }

    private float From(Collider2D hitbox) => ((Vector2)hitbox.bounds.center - vehicle.Position).magnitude;
}
