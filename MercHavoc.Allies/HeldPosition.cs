using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Units;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>
///     The places of the vehicles that take a position on one order (Common's <see cref="SquadPositions" /> and
///     <see cref="SquadPost" />): in its shape at its point, as far apart as they follow and as the widest of them needs. A place is
///     on ground the widest can stand on and drive to, clear of where other vehicles of their side hold and of where the player's vehicle is as the places are laid. When one of them is
///     destroyed or given another order, the rest close up.
/// </summary>
internal sealed class HeldPosition
{
    // How far from the ground a vehicle can stand on a point of it may be.
    private const float OnGround = 1f;

    // The room between two hulls, in which neither holds the other's place (Common's GiveWay.Holds).
    private const float Room = 2f * GiveWay.Margin;

    private readonly UnitOrder _order;
    private readonly SquadPositions _places = new();
    private readonly List<AiVehicle> _vehicles = [];
    private readonly List<(int Id, Numerics.Vector2 Position)> _members = [];
    private readonly Func<Numerics.Vector2, bool> _usable;
    private AiVehicle? _widest;
    private int _frame = -1;

    private HeldPosition(UnitOrder order)
    {
        _order = order;
        _usable = Usable;
    }

    /// <summary>The position <paramref name="order" /> has vehicles take, which those given the same one share.</summary>
    public static HeldPosition Of(UnitOrder order) =>
        AiVehicles.All.Select(vehicle => vehicle.HeldPosition).FirstOrDefault(position => position != null && ReferenceEquals(position._order, order)) ??
        new HeldPosition(order);

    /// <summary>The places <paramref name="vehicles" /> would take on <paramref name="order" />, in their order.</summary>
    public static IReadOnlyList<Vector2> Preview(UnitOrder order, IReadOnlyList<AiVehicle> vehicles)
    {
        var position = new HeldPosition(order);
        position._vehicles.AddRange(vehicles);
        position.Lay();
        return vehicles.Select(position.At).ToList();
    }

    /// <summary>The place of <paramref name="vehicle" />; the order's point for one that isn't to take the position.</summary>
    public Vector2 PlaceOf(AiVehicle vehicle)
    {
        if (_frame != Time.frameCount)
        {
            _frame = Time.frameCount;
            _vehicles.Clear();
            var all = AiVehicles.All;
            for (var i = 0; i < all.Count; i++)
                if (ReferenceEquals(all[i].Given, _order) && !all[i].IsDestroyed && !all[i].IsStoodDown)
                    _vehicles.Add(all[i]);
            Lay();
        }

        return At(vehicle);
    }

    private Vector2 At(AiVehicle vehicle) => AiSquads.Unity(_places.TryGet(vehicle.Index, out var place) ? place : _order.Point!.Value);

    private void Lay()
    {
        _members.Clear();
        _widest = null;
        var spacing = 0f;
        foreach (var vehicle in _vehicles)
        {
            _members.Add((vehicle.Index, AiSquads.Numeric(vehicle.Position)));
            spacing = Mathf.Max(spacing, vehicle.Tuning.FollowDistance);
            if (_widest == null || vehicle.Reach > _widest.Reach)
                _widest = vehicle;
        }

        if (_widest == null)
            return;
        spacing = Mathf.Max(spacing, 2f * _widest.Reach + Room);
        _places.Lay(new SquadPost(_order.Point!.Value, _order.Facing!.Value, _order.Shape!.Value, spacing), _members, _usable);
    }

    private bool Usable(Numerics.Vector2 at)
    {
        var point = AiSquads.Unity(at);
        foreach (var other in AiVehicles.OnSide(_widest!.Side))
            if (other.Order == AiOrder.Hold && !other.IsDestroyed && !other.IsStoodDown && !_vehicles.Contains(other) &&
                (other.HoldPosition - point).magnitude < _widest.Reach + other.Reach + Room)
                return false;
        if (_widest.Side == UnitSide.Player && PlayerHull.Passer() is { } player &&
            Numerics.Vector2.Distance(player.Position, at) < _widest.Reach + player.Reach + player.Margin + GiveWay.Margin)
            return false;
        return _widest.Navigation.Reaches(_widest.Position, point, OnGround);
    }
}
