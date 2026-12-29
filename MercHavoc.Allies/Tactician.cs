using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Tactics;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>
///     Chooses an AI vehicle's target among the opponents it sees and where it attacks one from, as its
///     <see cref="TacticsLevel" /> has it (Common's <see cref="TargetKept" /> and <see cref="BestRange" />).
/// </summary>
[Feature(AiVehicles.FeatureName)]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._unitComponent))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._essentialComponents))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._currentStructureHealth))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._structureHealth))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._currentArmorValue))]
[RequiresMember(typeof(UnitComponent), nameof(UnitComponent._armorValue))]
public sealed class Tactician(AiVehicle vehicle)
{
    // How often the vehicle looks for a place to attack from, in seconds.
    private const float PlaceInterval = 0.5f;

    private Collider2D? _target;
    private Component? _opponent;
    private Component? _attacked;
    private Vector2? _place;
    private float _nextPlace;

    /// <summary>What the vehicle does.</summary>
    public TacticsLevel Level { get; set; }

    /// <summary>
    ///     The hitbox to fire on, with <paramref name="nearest" /> the nearest one in sight of those <paramref name="within" /> the
    ///     vehicle's detection radius, nearest first. The one <paramref name="wanted" /> by the pilot's habit is their next target; it
    ///     doesn't take them off one they finish.
    /// </summary>
    public Collider2D Choose(Collider2D nearest, IReadOnlyList<Collider2D> within, Func<Collider2D, bool> sees, Collider2D? wanted = null)
    {
        var last = _target;
        var chosen = wanted != null ? wanted : nearest;
        if (Level >= TacticsLevel.FinishesTarget)
        {
            var kept = _opponent == null ? null : within.FirstOrDefault(hitbox => OpponentOf(hitbox) == _opponent && sees(hitbox));
            if (kept != null)
                chosen = OpponentOf(nearest) != _opponent && TargetKept.Keeps(From(kept), From(nearest)) ? kept : nearest;
            else if (wanted == null)
                chosen = within.Where(hitbox => TargetKept.IsAsNear(From(hitbox), From(nearest)) && sees(hitbox)).OrderBy(Condition).FirstOrDefault() ?? nearest;
        }

        _opponent = OpponentOf(chosen);
        if (Level >= TacticsLevel.AimsAtWeakSpot)
            chosen = within.FirstOrDefault(hitbox => OpponentOf(hitbox) == _opponent && IsVital(hitbox) && sees(hitbox)) ?? chosen;
        else if (Level >= TacticsLevel.FinishesTarget && last != null && OpponentOf(last) == _opponent && within.Contains(last) && sees(last))
            chosen = last;
        return _target = chosen;
    }

    /// <summary>
    ///     Where the vehicle attacks <paramref name="target" /> from, last seen at <paramref name="at" />, instead of from where its
    ///     squad has it stand (<paramref name="given" />); that place itself without a better one that is <paramref name="usable" />.
    ///     It goes no further off than <paramref name="most" />.
    /// </summary>
    public Vector2 PlaceFor(Collider2D target, Vector2 at, Vector2 given, float most, IReadOnlyList<WeaponRange> weapons, Func<Vector2, bool> usable)
    {
        if (Level < TacticsLevel.FightsAtBestRange)
            return given;
        var opponent = OpponentOf(target);
        if (opponent != _attacked)
        {
            _attacked = opponent;
            _nextPlace = 0f;
        }

        if (Time.time < _nextPlace)
            return _place ?? given;
        _nextPlace = Time.time + PlaceInterval;
        _place = null;
        if (BestRange.Of(weapons, most) is not { } range)
            return given;

        var straight = at + (given - at).normalized * range;
        _place = usable(straight) ? straight : null;
        return _place ?? given;
    }

    /// <summary>The unit <paramref name="hitbox" /> belongs to.</summary>
    public static Component OpponentOf(Collider2D hitbox) => hitbox.attachedRigidbody != null ? hitbox.attachedRigidbody : hitbox;

    /// <summary>
    ///     The way the unit <paramref name="hitbox" /> belongs to faces: that of the turret its core is on, or of a vehicle's body;
    ///     zero for a unit built from components without such a turret.
    /// </summary>
    public static Vector2 FacingOf(Collider2D hitbox)
    {
        var core = hitbox.GetComponentInParent<CoreComponent>();
        if (core == null)
            return OpponentOf(hitbox).transform.right;
        var part = core._essentialComponents.FirstOrDefault(essential => essential != null);
        var turret = part == null ? null : part.GetComponentInParent<UnitTurretHandler>();
        return turret == null ? Vector2.zero : turret.transform.right;
    }

    // What is left of the unit a hitbox belongs to, as a part of full.
    private static float Condition(Collider2D hitbox)
    {
        var (left, full) = HealthOf(hitbox);
        return full <= 0f ? 1f : left / full;
    }

    /// <summary>
    ///     What the unit <paramref name="hitbox" /> belongs to can take, now and when whole: its essential components, or its pooled
    ///     health.
    /// </summary>
    internal static (float Left, float Full) HealthOf(Collider2D hitbox)
    {
        var (left, full) = (0f, 0f);
        var core = hitbox.GetComponentInParent<CoreComponent>();
        if (core != null)
            foreach (var part in core._essentialComponents.Where(part => part != null))
                (left, full) = (left + part._currentStructureHealth + part._currentArmorValue, full + part._structureHealth + part._armorValue);
        else if (hitbox.GetComponentInParent<HealthHandler>() is var health && health != null)
            (left, full) = (health._currentHealth + health._currentArmor + health._currentShield, health._maxHealth + health._maxArmor + health._maxShield);
        return (left, full);
    }

    // True for a hitbox whose hits bring its unit down: an essential component of one built from components, or the hull of any other.
    private static bool IsVital(Collider2D hitbox)
    {
        var handler = hitbox.GetComponentInParent<HitHandler>();
        if (handler == null || handler._unitComponent == null)
            return handler != null;
        var core = hitbox.GetComponentInParent<CoreComponent>();
        return core != null && core._essentialComponents.Contains(handler._unitComponent);
    }

    private float From(Collider2D hitbox) => ((Vector2)hitbox.bounds.center - vehicle.Position).magnitude;
}
