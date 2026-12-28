using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>An opponent that an order is about.</summary>
public interface IOpponentTarget : IOrderTarget
{
    /// <summary>True for a hitbox of the opponent.</summary>
    bool Has(Collider2D hitbox);
}

/// <summary>
///     What the vehicles given one Focus Fire or Flank order share: the opponent, where their squad last saw it (Common's
///     <see cref="LastSeen" />) and, on Flank, the side of it they attack from. They know only what the squad sees: the vehicles
///     that follow their leader, and the player's vehicle.
/// </summary>
internal sealed class MarkedOpponent
{
    private const float LookInterval = 0.25f;
    private const int TerrainLayer = 0;

    // How far round the opponent others matter to where the vehicles stand.
    private const float OthersRadius = 80f;

    private readonly List<(Vector2 From, float Radius)> _eyes = [];
    private readonly List<Vector2> _others = [];
    private readonly UnitOrder _order;
    private readonly IOpponentTarget _opponent;
    private readonly LastSeen _seen;
    private float _nextLook;

    private MarkedOpponent(UnitOrder order, IOpponentTarget opponent)
    {
        _order = order;
        _opponent = opponent;
        _seen = new LastSeen(opponent.Position);
    }

    /// <summary>Where the opponent was last seen; where it was as the order was given until then.</summary>
    public Vector2 At => AiSquads.Unity(_seen.At);

    /// <summary>True for a Flank order, false for a Focus Fire order.</summary>
    public bool IsFlanked => _order.Kind == OrderKind.Flank;

    /// <summary>
    ///     The side of the opponent the vehicles attack from: 1 for the left as their leader sees it, -1 for the right, 0 until
    ///     they have places on one.
    /// </summary>
    public int Side { get; set; }

    /// <summary>True once the opponent is destroyed or lost.</summary>
    public bool IsOver => !_opponent.Exists || _seen.Lost;

    /// <summary>What vehicles given <paramref name="order" /> share; null for another order than Focus Fire and Flank.</summary>
    public static MarkedOpponent? Of(UnitOrder order)
    {
        if (order.Kind is not (OrderKind.FocusFire or OrderKind.Flank) || order.Target is not IOpponentTarget opponent)
            return null;
        return AiVehicles.All.Select(vehicle => vehicle.GivenMark).FirstOrDefault(mark => mark != null && ReferenceEquals(mark._order, order)) ??
               new MarkedOpponent(order, opponent);
    }

    /// <summary>True for a hitbox of the opponent.</summary>
    public bool IsAt(Collider2D hitbox) => _opponent.Has(hitbox);

    /// <summary>Looks for the opponent with the eyes of the squad that follows <paramref name="leader" />.</summary>
    public void Look(Transform? leader)
    {
        if (Time.time < _nextLook || !_opponent.Exists)
            return;
        _nextLook = Time.time + LookInterval;
        _eyes.Clear();
        if (PlayerUnit.Position() is { } player)
            _eyes.Add((player, AiTuning.Default.DetectionRadius));
        var vehicles = AiVehicles.All;
        for (var i = 0; i < vehicles.Count; i++)
            if (vehicles[i] is { Side: UnitSide.Player, IsDestroyed: false, IsStoodDown: false } vehicle && vehicle.Leader == leader)
                _eyes.Add((vehicle.Position, vehicle.Tuning.DetectionRadius));
        _seen.Observe(Time.time, IsSeen(AiSquads.Unity(_opponent.Position)) ? _opponent.Position : null, IsSeen(At));

        _others.Clear();
        foreach (var hitbox in Physics2D.OverlapCircleAll(At, OthersRadius, 1 << UnitSide.Player.OpposingLayer()))
            if (!IsAt(hitbox) && IsSeen(hitbox.bounds.center))
                _others.Add(hitbox.bounds.center);
    }

    /// <summary>How far the nearest other opponent the squad sees is from <paramref name="point" />.</summary>
    public float FromOthers(Vector2 point)
    {
        var nearest = float.PositiveInfinity;
        foreach (var other in _others)
            nearest = Mathf.Min(nearest, (other - point).magnitude);
        return nearest;
    }

    /// <summary>True if no terrain stands between the two points.</summary>
    public static bool IsClear(Vector2 from, Vector2 to) => Physics2D.Linecast(from, to, 1 << TerrainLayer).collider == null;

    private bool IsSeen(Vector2 at)
    {
        foreach (var (from, radius) in _eyes)
            if ((at - from).magnitude <= radius && IsClear(from, at))
                return true;
        return false;
    }
}
