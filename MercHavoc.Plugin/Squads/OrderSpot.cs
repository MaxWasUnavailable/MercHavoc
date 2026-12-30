using System;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Allies;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Contracts;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Plugin.Squads;

/// <summary>An enemy, an escorted unit or a site as the target of an order.</summary>
/// <param name="name">Its name, for the debug channel.</param>
/// <param name="exists">Whether it is still there.</param>
/// <param name="position">Where it is while it exists; asked only then.</param>
/// <param name="reach">How far it reaches from there.</param>
/// <param name="root">The object an enemy's hitboxes are under; null for an escorted unit or a site.</param>
/// <param name="drives">True for an escorted unit.</param>
/// <param name="vehicle">An escorted unit of the game mode; null for one of the game's own, an enemy or a site.</param>
internal sealed class OrderTarget(string name, Func<bool> exists, Func<Vector2> position, float reach, Transform? root = null, bool drives = false,
    AiVehicle? vehicle = null) : IOpponentTarget, IWardTarget
{
    private Vector2 _lastPosition = position();
    private Vector2? _knownAt;

    /// <inheritdoc />
    public bool Drives => drives;

    /// <inheritdoc />
    public AiVehicle? Vehicle => vehicle;

    /// <inheritdoc />
    public bool Has(Collider2D hitbox) => root != null && hitbox.transform.IsChildOf(root);

    /// <inheritdoc />
    public bool Exists => exists();

    /// <summary>Where it is, or was last asked once it is gone.</summary>
    public Numerics.Vector2 Position
    {
        get
        {
            if (exists())
                _lastPosition = position();
            return new Numerics.Vector2(_lastPosition.x, _lastPosition.y);
        }
    }

    /// <inheritdoc />
    public Numerics.Vector2 KnownAt => _knownAt is { } known ? new Numerics.Vector2(known.x, known.y) : Position;

    /// <summary>How far it reaches from its position.</summary>
    public float Reach => reach;

    /// <summary>The object an enemy's hitboxes are under; null for an escorted unit or a site.</summary>
    public Transform? Root => root;

    /// <summary>The same target, known to be at <paramref name="place" /> wherever it is.</summary>
    public OrderTarget LastSeenAt(Vector2 place) => new(name, exists, position, reach, root, drives, vehicle) { _knownAt = place };

    /// <inheritdoc />
    public override string ToString() => name;
}

/// <summary>A spot in the mission that an order is given at, and what is there.</summary>
[RequiresMember(typeof(EscortTarget), nameof(EscortTarget._controller))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._selectedObjectiveTargets))]
internal sealed class OrderSpot
{
    // How far beside a unit the pointer may be.
    private const float Slack = 1.5f;

    // From the player's unit to the spot as it is made.
    private readonly Numerics.Vector2 _away;

    /// <summary>The spot at <paramref name="at" /> on the ground with what is there now: of several units the nearest.</summary>
    public OrderSpot(Vector2 at) : this(at, Slack, EnemyUnits.Living().Select(Of))
    {
    }

    /// <summary>
    ///     The spot at <paramref name="at" /> with what is there now, up to <paramref name="slack" /> beside it: of several units
    ///     the nearest, and of the <paramref name="enemies" /> by where each is known to be (<see cref="OrderTarget.KnownAt" />).
    /// </summary>
    public OrderSpot(Vector2 at, float slack, IEnumerable<OrderTarget> enemies)
    {
        At = at;
        _away = Away();
        Enemy = Nearest(at, slack, enemies);
        Ward = Nearest(at, slack, Wards());
        Ground = Ward != null || GroundSpots.Walkable(at);
    }

    /// <summary>Where it is.</summary>
    public Vector2 At { get; }

    /// <summary>The living enemy at the spot, or null.</summary>
    public OrderTarget? Enemy { get; }

    /// <summary>The escorted unit on its way or the standing site at the spot, or null.</summary>
    public OrderTarget? Ward { get; }

    /// <summary>True if a unit can stand there, or beside the <see cref="Ward" /> there.</summary>
    public bool Ground { get; }

    /// <summary>Every escorted unit on its way, the game mode's and the map's own, and every standing site to protect.</summary>
    public static IEnumerable<OrderTarget> Wards() =>
        EscortGroup.All.Where(group => !group.StoodDown).SelectMany(group => group.Units).Where(unit => !unit.Home && !unit.Lost)
            .Select(unit => new OrderTarget(unit.Name, () => !unit.Home && !unit.Lost, () => unit.Position, unit.Vehicle.Reach, drives: true, vehicle: unit.Vehicle))
            .Concat(MapEscorts())
            .Concat(ProtectTarget.ShelledSites().Select(site => new OrderTarget(site.ToString(), () => !site.IsLost, () => site.Position, site.Reach)));

    /// <summary><paramref name="enemy" /> as a target.</summary>
    public static OrderTarget Of(EnemyUnit enemy) => new(enemy.Name, () => enemy.Alive, () => enemy.Position, Reach(enemy), Root(enemy));

    /// <summary>
    ///     The order <paramref name="order" /> given here. A position is taken in <paramref name="shape" />, facing along
    ///     <paramref name="facing" />, or without one away from where the player's unit was as the spot was made.
    /// </summary>
    /// <exception cref="InvalidOperationException">What the order is about isn't here.</exception>
    public UnitOrder Give(SquadOrder order, SquadShape shape, Vector2? facing = null) => order switch
    {
        SquadOrder.Follow => UnitOrder.Follow,
        SquadOrder.Engage => UnitOrder.Engage,
        SquadOrder.Hold => UnitOrder.Hold,
        SquadOrder.TakePosition => UnitOrder.TakePosition(new Numerics.Vector2(At.x, At.y),
            facing is { } way ? new Numerics.Vector2(way.x, way.y) : _away,OrderTerms.Of(shape)),
        SquadOrder.Flank => UnitOrder.Flank(Enemy ?? throw Missing(order)),
        SquadOrder.FocusFire => UnitOrder.FocusFire(Enemy ?? throw Missing(order)),
        _ => UnitOrder.Guard(Ward ?? throw Missing(order))
    };

    // The units of the map's own active escort objectives.
    private static IEnumerable<OrderTarget> MapEscorts()
    {
        foreach (var escort in ContractRun.Objectives().Where(o => o.State == MissionObjective.ObjectiveState.active)
                     .SelectMany(o => o._selectedObjectiveTargets ?? []).OfType<EscortTarget>())
            if (escort != null && HeldSite.Of(escort) is { IsLost: false } unit)
                yield return new OrderTarget(unit.ToString(), () => !unit.IsLost && escort != null && !(escort._controller != null && escort._controller.ReachedDestination),
                    () => unit.Position, unit.Reach, drives: true);
    }

    private static InvalidOperationException Missing(SquadOrder order) => new($"Nothing to {OrderReadout.Name(order).ToLowerInvariant()} at the spot");

    private Numerics.Vector2 Away()
    {
        var away = PlayerUnit.Position() is { } player ? At - player : Vector2.up;
        return away.sqrMagnitude < 0.01f ? Numerics.Vector2.UnitY : new Numerics.Vector2(away.x, away.y);
    }

    private static OrderTarget? Nearest(Vector2 at, float slack, IEnumerable<OrderTarget> targets)
    {
        OrderTarget? nearest = null;
        var least = float.MaxValue;
        foreach (var target in targets)
        {
            var distance = (new Vector2(target.KnownAt.X, target.KnownAt.Y) - at).magnitude;
            if (distance > target.Reach + slack || distance >= least)
                continue;
            (nearest, least) = (target, distance);
        }

        return nearest;
    }

    private static Transform? Root(EnemyUnit enemy)
    {
        if (enemy.GameObject is not { } part || part == null)
            return null;
        var unit = part.GetComponentInParent<Unit>();
        return unit != null ? unit.transform : part.transform;
    }

    private static float Reach(EnemyUnit enemy)
    {
        if (enemy.Vehicle is { } vehicle && vehicle != null)
            return vehicle.Reach;
        if (enemy.Core == null)
            return 0f;
        var unit = enemy.Core.GetComponentInParent<Unit>();
        return HullReach.Of(unit != null ? unit.gameObject : enemy.Core.gameObject, enemy.Position, 1 << EnemyUnits.EnemyLayer);
    }
}
