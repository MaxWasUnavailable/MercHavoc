using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Units;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>An opponent that an order is about.</summary>
public interface IOpponentTarget : IOrderTarget
{
    /// <summary>Where the opponent is as far as whoever gives the order knows.</summary>
    Numerics.Vector2 KnownAt { get; }

    /// <summary>True for a hitbox of the opponent.</summary>
    bool Has(Collider2D hitbox);
}

/// <summary>
///     What the vehicles given one Focus Fire or Flank order share: the opponent, where their squad last saw it (Common's
///     <see cref="LastSeen" />) and, on Flank, the side of it they attack from. They know only what the squad sees
///     (<see cref="SquadEyes" />).
/// </summary>
internal sealed class MarkedOpponent
{
    private const int TerrainLayer = 0;

    // How far round the opponent others matter to where the vehicles stand.
    private const float OthersRadius = 80f;

    private readonly SquadEyes _eyes = new();
    private readonly List<Vector2> _others = [];
    private readonly UnitOrder _order;
    private readonly IOpponentTarget _opponent;
    private readonly LastSeen _seen;
    private float _nextLook;

    private MarkedOpponent(UnitOrder order, IOpponentTarget opponent)
    {
        _order = order;
        _opponent = opponent;
        _seen = new LastSeen(opponent.KnownAt);
    }

    /// <summary>Where the opponent was last seen; where it was known to be as the order was given until then.</summary>
    public Vector2 At => AiSquads.Unity(_seen.At);

    /// <summary>True for a Flank order, false for a Focus Fire order.</summary>
    public bool IsFlanked => _order.Kind == OrderKind.Flank;

    /// <summary>
    ///     The side of the opponent the vehicles attack from: 1 for the left as their leader sees it, -1 for the right, 0 until
    ///     they have places on one.
    /// </summary>
    public int Side { get; set; }

    /// <summary>True while their places on that side are clear of the other opponents the squad sees.</summary>
    public bool ClearOfOthers { get; set; }

    /// <summary>How long each of the vehicles has been without a place to attack from.</summary>
    public Placeless Placeless { get; } = new();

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
        _nextLook = Time.time + SquadEyes.LookInterval;
        _eyes.Open(leader);
        _seen.Observe(Time.time, _eyes.Sees(_opponent.Position) ? _opponent.Position : null, _eyes.Sees(_seen.At));

        _others.Clear();
        foreach (var hitbox in Physics2D.OverlapCircleAll(At, OthersRadius, 1 << UnitSide.Player.OpposingLayer()))
            if (!IsAt(hitbox) && _eyes.Sees(AiSquads.Numeric(hitbox.bounds.center)))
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
}
