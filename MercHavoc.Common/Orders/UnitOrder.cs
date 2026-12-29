using System;
using System.Numerics;

namespace MercHavoc.Common.Orders;

/// <summary>The orders a unit or its squad is given.</summary>
public enum OrderKind
{
    /// <summary>Follow the leader in formation.</summary>
    Follow,

    /// <summary>Attack the nearest opponents.</summary>
    Engage,

    /// <summary>Stay where the order was given.</summary>
    Hold,

    /// <summary>Drive to a point and hold there in a shape, facing a way.</summary>
    TakePosition,

    /// <summary>Attack an opponent from the side away from the player's line of fire.</summary>
    Flank,

    /// <summary>Attack one opponent before any other.</summary>
    FocusFire,

    /// <summary>Stay with an escorted unit or a site and screen it.</summary>
    Guard
}

/// <summary>The shape a squad holds a position in.</summary>
public enum PositionShape
{
    /// <summary>An arc round the point.</summary>
    Arc,

    /// <summary>Side by side across the facing.</summary>
    Line,

    /// <summary>One in front, the others back to either side.</summary>
    Wedge,

    /// <summary>One behind another along the facing.</summary>
    Column
}

/// <summary>What an order is about: an opponent, an escorted unit or a site.</summary>
public interface IOrderTarget
{
    /// <summary>False once it is destroyed or gone.</summary>
    bool Exists { get; }

    /// <summary>Where it is now.</summary>
    Vector2 Position { get; }
}

/// <summary>
///     An order with what its kind needs: a point, facing and shape for <see cref="OrderKind.TakePosition" />, a target for
///     <see cref="OrderKind.Flank" />, <see cref="OrderKind.FocusFire" /> and <see cref="OrderKind.Guard" />. How it is carried
///     out also depends on the unit's <see cref="Stance" />, which is no part of the order: any order goes with any stance.
/// </summary>
public sealed record UnitOrder
{
    private UnitOrder(OrderKind kind)
    {
        Kind = kind;
    }

    /// <summary>Follow the leader.</summary>
    public static UnitOrder Follow { get; } = new(OrderKind.Follow);

    /// <summary>Attack the nearest opponents.</summary>
    public static UnitOrder Engage { get; } = new(OrderKind.Engage);

    /// <summary>Stay; every unit holds where it is when it gets the order.</summary>
    public static UnitOrder Hold { get; } = new(OrderKind.Hold);

    /// <summary>The kind of order.</summary>
    public OrderKind Kind { get; }

    /// <summary>The point to take; null for an order without one.</summary>
    public Vector2? Point { get; private init; }

    /// <summary>The way to face at <see cref="Point" />, of length 1; null for an order without one.</summary>
    public Vector2? Facing { get; private init; }

    /// <summary>The shape to hold at <see cref="Point" />; null for an order without one.</summary>
    public PositionShape? Shape { get; private init; }

    /// <summary>What the order is about; null for an order without a target.</summary>
    public IOrderTarget? Target { get; private init; }

    /// <summary>What the order comes down to: whether the unit follows, attacks or stays.</summary>
    public AiOrder Drive => Kind switch
    {
        OrderKind.Engage or OrderKind.Flank or OrderKind.FocusFire => AiOrder.Engage,
        OrderKind.Hold or OrderKind.TakePosition or OrderKind.Guard => AiOrder.Hold,
        _ => AiOrder.Follow
    };

    /// <summary>False once what the order is about is gone.</summary>
    public bool Stands => Target is not { Exists: false };

    /// <summary>The order without a point or target that <paramref name="order" /> stands for.</summary>
    public static UnitOrder Of(AiOrder order) => order switch
    {
        AiOrder.Engage => Engage,
        AiOrder.Hold => Hold,
        _ => Follow
    };

    /// <summary>Hold <paramref name="point" /> in <paramref name="shape" />, facing along <paramref name="facing" /> (any length but 0).</summary>
    /// <exception cref="ArgumentException"><paramref name="facing" /> has no length.</exception>
    public static UnitOrder TakePosition(Vector2 point, Vector2 facing, PositionShape shape)
    {
        if (facing == Vector2.Zero)
            throw new ArgumentException("A position faces some way", nameof(facing));
        return new UnitOrder(OrderKind.TakePosition) { Point = point, Facing = Vector2.Normalize(facing), Shape = shape };
    }

    /// <summary>Attack <paramref name="opponent" /> from the side.</summary>
    public static UnitOrder Flank(IOrderTarget opponent) => new(OrderKind.Flank) { Target = opponent };

    /// <summary>Attack <paramref name="opponent" /> before any other.</summary>
    public static UnitOrder FocusFire(IOrderTarget opponent) => new(OrderKind.FocusFire) { Target = opponent };

    /// <summary>Stay with <paramref name="ward" /> and screen it.</summary>
    public static UnitOrder Guard(IOrderTarget ward) => new(OrderKind.Guard) { Target = ward };
}
