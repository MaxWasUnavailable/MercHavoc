using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Units;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>What a Guard order is about: an escorted unit or a site.</summary>
public interface IWardTarget : IOrderTarget
{
    /// <summary>How far it reaches from its position.</summary>
    float Reach { get; }

    /// <summary>True for a unit, which drives; false for a site.</summary>
    bool Drives { get; }

    /// <summary>The AI vehicle it is; null for a site and for a unit of the game's own.</summary>
    AiVehicle? Vehicle { get; }
}

/// <summary>
///     What the vehicles given one Guard order share: the ward and their places round it (Common's <see cref="WardScreen" />),
///     which move along with it. They face the opponent nearest the ward that it or one of them has in sight, the same one among
///     several about as near. With none they face the way a vehicle heads, and stand evenly round a site, the first of them on its
///     far side as the player saw it. Places are off the way of the ward and the column behind it unless it stands facing an
///     opponent, clear of the other vehicles that aren't guards and out of the player's line of fire.
/// </summary>
internal sealed class Guard
{
    // How often the places are checked, in seconds.
    private const float LayInterval = 0.5f;

    // How far from the ground a vehicle can stand on a point of it may be.
    private const float OnGround = 1f;

    // How far on past the ward's path the guards keep off its way, which the vehicles behind it come along.
    private const float WayAhead = 30f;

    // How much nearer to another vehicle than a new place a kept one may be.
    private const float KeptSlack = 3f;

    private readonly UnitOrder _order;
    private readonly IWardTarget _ward;
    private readonly SquadLead _lead;
    private readonly WardScreen _screen = new();
    private readonly FacedOpponent<Collider2D> _faced = new();
    private readonly List<AiVehicle> _vehicles = [];
    private readonly List<ScreenMember> _members = [];
    private readonly List<Numerics.Vector2> _others = [];
    private readonly List<(Collider2D Opponent, float Distance)> _seen = [];
    private readonly List<Numerics.Vector2> _way = [];
    private AiVehicle? _widest;
    private (bool Threat, bool KeepsOff) _laidFor;
    private float _nextLay;
    private int _frame = -1;

    private Guard(UnitOrder order, IWardTarget ward)
    {
        _order = order;
        _ward = ward;
        var away = PlayerUnit.Position() is { } player ? ward.Position - AiSquads.Numeric(player) : Numerics.Vector2.UnitX;
        _lead = new SquadLead(ward.Position, ward.Vehicle is { } vehicle ? AiSquads.Numeric(vehicle.Facing) : away.LengthSquared() < 0.01f ? Numerics.Vector2.UnitX : away);
    }

    /// <summary>True once the ward is destroyed, gone or home.</summary>
    public bool IsOver => !_ward.Exists;

    /// <summary>True while the ward drives.</summary>
    public bool IsMoving => _lead.IsMoving;

    /// <summary>The ward's velocity.</summary>
    public Numerics.Vector2 Velocity => _lead.Velocity;

    /// <summary>Where the ward is.</summary>
    public Vector2 At => AiSquads.Unity(_ward.Position);

    /// <summary>How far the ward reaches from there.</summary>
    public float Reach => _ward.Reach;

    /// <summary>True for a ward that drives, false for a site.</summary>
    public bool Drives => _ward.Drives;

    private AiVehicle? Ward => _ward.Vehicle;

    /// <summary>What vehicles given <paramref name="order" /> share; null for another order than Guard.</summary>
    public static Guard? Of(UnitOrder order)
    {
        if (order.Kind != OrderKind.Guard || order.Target is not IWardTarget ward)
            return null;
        return AiVehicles.All.Select(vehicle => vehicle.Guard).FirstOrDefault(guard => guard != null && ReferenceEquals(guard._order, order)) ?? new Guard(order, ward);
    }

    /// <summary>The place of <paramref name="vehicle" /> by the ward; where it is while it has none.</summary>
    public Vector2 PlaceOf(AiVehicle vehicle)
    {
        if (!_vehicles.Contains(vehicle) && Guards(vehicle))
            (_frame, _nextLay) = (-1, 0f);
        Refresh();
        return _screen.TryGet(vehicle.Index, _ward.Position, out var place) ? AiSquads.Unity(place) : vehicle.Position;
    }

    private void Refresh()
    {
        if (_frame == Time.frameCount || IsOver)
            return;
        _frame = Time.frameCount;
        _lead.Observe(_ward.Position, Time.time);
        if (Time.time < _nextLay && _vehicles.All(Guards))
            return;
        _nextLay = Time.time + LayInterval;
        Gather();
        if (_widest != null)
            Lay();
    }

    private bool Guards(AiVehicle vehicle) => ReferenceEquals(vehicle.Given, _order) && !vehicle.IsDestroyed && !vehicle.IsStoodDown;

    private void Gather()
    {
        _vehicles.Clear();
        _members.Clear();
        _seen.Clear();
        _widest = null;
        var all = AiVehicles.All;
        for (var i = 0; i < all.Count; i++)
        {
            if (!Guards(all[i]))
                continue;
            _vehicles.Add(all[i]);
            _members.Add(new ScreenMember(all[i].Index, AiSquads.Numeric(all[i].Position), all[i].TopSpeed));
            See(all[i]);
            if (_widest == null || all[i].Reach > _widest.Reach)
                _widest = all[i];
        }

        if (Ward != null)
            See(Ward);
    }

    private void See(AiVehicle vehicle)
    {
        if (vehicle.IsEngaged && vehicle.EngageTarget is { } opponent)
            _seen.Add((opponent, ((Vector2)opponent.bounds.center - AiSquads.Unity(_ward.Position)).magnitude));
    }

    private void Lay()
    {
        var ward = _ward.Position;
        var threat = AiSquad.Choose(_faced, _seen);
        var distance = Mathf.Max(_vehicles.Max(vehicle => vehicle.Tuning.FollowDistance), 2f * _widest!.Reach + 2f * GiveWay.Margin);
        var radius = WardScreen.Radius(_ward.Reach, _widest.Reach, distance);
        var spacing = threat == null && !Drives ? WardScreen.AllRound(_members.Count, radius, distance) : distance;
        var facing = threat == null ? _lead.Heading : AiSquads.Numeric(threat.bounds.center) - ward;
        var keepsOff = Drives && (threat == null || !_lead.IsStill(Time.time));
        if (_laidFor != (threat != null, keepsOff))
            _screen.Clear();
        _laidFor = (threat != null, keepsOff);
        _way.Clear();
        if (facing == Numerics.Vector2.Zero)
            facing = Numerics.Vector2.UnitX;
        var convoy = Convoy(facing);
        if (keepsOff)
        {
            for (var i = (convoy?.Column.Count ?? 0) - 1; i > 0; i--)
                _way.Add(convoy!.Value.Column[i]);
            if (Ward != null)
                Ward.WayAhead(_way, WayAhead);
            else
                _way.AddRange([ward, ward + _lead.Heading * WayAhead]);
        }

        _screen.Lay(Time.time, ward, facing, radius, spacing, _members, threat == null ? null : AiSquads.Of(_widest)?.LineOfFire, Beside, Behind, convoy);
    }

    // The ward with the escorted units that drive behind it; null for a site and for a unit that stands with none behind it. A
    // unit with none behind it has the guards file away from where they face.
    private WardConvoy? Convoy(Numerics.Vector2 facing)
    {
        if (!Drives)
            return null;
        _others.Clear();
        var all = AiVehicles.All;
        for (var i = 0; i < all.Count; i++)
            if (all[i] is { Side: UnitSide.Player, TakesStance: false, IsDestroyed: false, IsStoodDown: false } other && other != Ward)
                _others.Add(AiSquads.Numeric(other.Position));
        var convoy = WardConvoy.Behind(_ward.Position, _lead.Heading == Numerics.Vector2.Zero ? facing : _lead.Heading, _others, _lead.Velocity);
        if (convoy.Column.Count > 1)
            return convoy;
        return _lead.IsStill(Time.time) ? null : convoy with { Heading = facing };
    }

    // On the arc no wall stands between a guard and its ward.
    private bool Beside(Numerics.Vector2 point)
    {
        if (!Behind(point))
            return false;
        var ward = AiSquads.Unity(_ward.Position);
        var at = AiSquads.Unity(point);
        return MarkedOpponent.IsClear(at, ward + Vector2.ClampMagnitude(at - ward, _ward.Reach));
    }

    private bool Behind(Numerics.Vector2 point)
    {
        var reach = _widest!.Reach;
        var slack = IsKept(point) ? KeptSlack : 0f;
        if (WardScreen.IsOnWay(point, _way, _ward.Reach + reach + GiveWay.Margin - slack))
            return false;
        var all = AiVehicles.All;
        for (var i = 0; i < all.Count; i++)
            if (all[i] is { Side: UnitSide.Player, IsDestroyed: false, IsStoodDown: false } other && other != Ward && !_vehicles.Contains(other) &&
                Numerics.Vector2.Distance(AiSquads.Numeric(other.Position), point) < reach + other.Reach + GiveWay.Margin - slack)
                return false;
        if (PlayerHull.Passer() is { } player && Numerics.Vector2.Distance(player.Position, point) < reach + player.Reach + player.Margin - slack)
            return false;
        return _widest.Navigation.Reaches(_widest.Position, AiSquads.Unity(point), OnGround);
    }

    private bool IsKept(Numerics.Vector2 point)
    {
        foreach (var (id, _, _) in _members)
            if (_screen.TryGet(id, _ward.Position, out var place) && Numerics.Vector2.DistanceSquared(place, point) < 0.01f)
                return true;
        return false;
    }
}
