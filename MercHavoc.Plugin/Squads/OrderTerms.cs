using MercHavoc.Common.Orders;
using MercHavoc.Core.Squads;

namespace MercHavoc.Plugin.Squads;

/// <summary>The orders and stances the player gives, as those AI vehicles take, and back.</summary>
internal static class OrderTerms
{
    /// <summary>The player's order that <paramref name="kind" /> is.</summary>
    public static SquadOrder Of(OrderKind kind) => kind switch
    {
        OrderKind.Follow => SquadOrder.Follow,
        OrderKind.Engage => SquadOrder.Engage,
        OrderKind.Hold => SquadOrder.Hold,
        OrderKind.TakePosition => SquadOrder.TakePosition,
        OrderKind.Flank => SquadOrder.Flank,
        OrderKind.FocusFire => SquadOrder.FocusFire,
        _ => SquadOrder.Guard
    };

    /// <summary>The shape vehicles take a position in for <paramref name="shape" />.</summary>
    public static PositionShape Of(SquadShape shape) => shape switch
    {
        SquadShape.Arc => PositionShape.Arc,
        SquadShape.Line => PositionShape.Line,
        SquadShape.Wedge => PositionShape.Wedge,
        _ => PositionShape.Column
    };

    /// <summary>The player's stance that <paramref name="stance" /> is; null for none.</summary>
    public static SquadStance? Of(Stance? stance) => stance switch
    {
        Stance.Aggressive => SquadStance.Aggressive,
        Stance.Defensive => SquadStance.Defensive,
        Stance.Evasive => SquadStance.Evasive,
        _ => null
    };

    /// <summary>The stance <paramref name="stance" /> gives a vehicle; null for none.</summary>
    public static Stance? Of(SquadStance? stance) => stance switch
    {
        SquadStance.Aggressive => Stance.Aggressive,
        SquadStance.Defensive => Stance.Defensive,
        SquadStance.Evasive => Stance.Evasive,
        _ => null
    };
}
