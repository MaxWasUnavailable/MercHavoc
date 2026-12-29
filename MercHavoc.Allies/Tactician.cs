using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Tactics;
using Units.ComponentSystem;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>
///     Chooses an AI vehicle's target among the opponents it sees and where it attacks one from, as its
///     <see cref="TacticsLevel" /> has it (Common's <see cref="TargetKept" />, <see cref="BestRange" /> and
///     <see cref="AttackAngle" />).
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

    private readonly AttackAngle _angle = new();
    private Collider2D? _target;
    private Component? _opponent;
    private Component? _attacked;
    private Vector2? _place;
    private float _nextPlace;

    /// <summary>What the vehicle does.</summary>
    public TacticsLevel Level { get; set; }

    /// <summary>
    ///     The hitbox to fire on, with <paramref name="nearest" /> the nearest one in sight of those <paramref name="within" /> the
    ///     vehicle's detection radius, nearest first.
    /// </summary>
    public Collider2D Choose(Collider2D nearest, IReadOnlyList<Collider2D> within, Func<Collider2D, bool> sees)
    {
        var last = _target;
        var chosen = nearest;
        if (Level >= TacticsLevel.FinishesTarget)
        {
            var kept = _opponent == null ? null : within.FirstOrDefault(hitbox => OpponentOf(hitbox) == _opponent && sees(hitbox));
            if (kept == null)
                chosen = within.Where(hitbox => TargetKept.IsAsNear(From(hitbox), From(nearest)) && sees(hitbox)).OrderBy(Condition).FirstOrDefault() ?? nearest;
            else if (OpponentOf(nearest) != _opponent && TargetKept.Keeps(From(kept), From(nearest)))
                chosen = kept;
        }

        _opponent = OpponentOf(chosen);
        if (Level >= TacticsLevel.GoesForWeakSide)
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
            _angle.Forget();
            _nextPlace = 0f;
        }

        if (Time.time < _nextPlace)
            return _place ?? given;
        _nextPlace = Time.time + PlaceInterval;
        _place = null;
        if (BestRange.Of(weapons, most) is not { } range)
            return given;
        // Only a unit built from components has sides that differ; a vehicle's health is one pool.
        if (Level >= TacticsLevel.GoesForWeakSide && target.GetComponentInParent<CoreComponent>() != null)
        {
            var attack = new Attack(AiSquads.Numeric(vehicle.Position), AiSquads.Numeric(given), AiSquads.Numeric(at), AiSquads.Numeric(FacingOf(target)), range, Others(opponent));
            _place = _angle.Next(attack, point => usable(AiSquads.Unity(point))) is { } place ? AiSquads.Unity(place) : null;
        }

        var straight = at + (given - at).normalized * range;
        return (_place ??= usable(straight) ? straight : null) ?? given;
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

    // What is left of the unit a hitbox belongs to, as a part of full: of its essential components, or its pooled health.
    private static float Condition(Collider2D hitbox)
    {
        var (left, full) = (0f, 0f);
        var core = hitbox.GetComponentInParent<CoreComponent>();
        if (core != null)
            foreach (var part in core._essentialComponents.Where(part => part != null))
                (left, full) = (left + part._currentStructureHealth + part._currentArmorValue, full + part._structureHealth + part._armorValue);
        else if (hitbox.GetComponentInParent<HealthHandler>() is var health && health != null)
            (left, full) = (health._currentHealth + health._currentArmor + health._currentShield, health._maxHealth + health._maxArmor + health._maxShield);
        return full <= 0f ? 1f : left / full;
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

    // Where the other opponents the vehicle's squad knows of are, each unit once.
    private List<Numerics.Vector2> Others(Component opponent)
    {
        var others = new List<Numerics.Vector2>();
        var units = new HashSet<Component> { opponent };
        foreach (var (hitbox, seenAt) in AiSquads.Of(vehicle)?.KnownOpponents() ?? [])
            if (hitbox != null && units.Add(OpponentOf(hitbox)))
                others.Add(seenAt);
        return others;
    }

    private float From(Collider2D hitbox) => ((Vector2)hitbox.bounds.center - vehicle.Position).magnitude;
}
