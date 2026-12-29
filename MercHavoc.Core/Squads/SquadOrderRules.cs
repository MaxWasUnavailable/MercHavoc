using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Squads;

/// <summary>What the player gives orders at: whom they go to and what is at the spot.</summary>
/// <param name="Addressed">Whom the orders go to.</param>
public sealed record OrderSituation(Addressee Addressed)
{
    /// <summary>True while escorted units are stranded.</summary>
    public bool EscortStranded { get; init; }

    /// <summary>True if an enemy the squad sees is at the spot.</summary>
    public bool Enemy { get; init; }

    /// <summary>True if an escorted unit or a site to protect is at the spot.</summary>
    public bool Ward { get; init; }

    /// <summary>True if a unit can stand at the spot.</summary>
    public bool Ground { get; init; }

    /// <summary>True if the orders go to two or more units, which take a position in a shape.</summary>
    public bool Several { get; init; }

    /// <summary>The orders that can be given at all.</summary>
    public IReadOnlyCollection<SquadOrder> CarriedOut { get; init; } = SquadOrderRules.CarriedOut;
}

/// <summary>Which orders and stances can be given.</summary>
public static class SquadOrderRules
{
    /// <summary>The orders units carry out. Any other can't be given: the order wheel shows it greyed out.</summary>
    public static IReadOnlyCollection<SquadOrder> CarriedOut { get; } =
        [SquadOrder.Follow, SquadOrder.Engage, SquadOrder.Hold, SquadOrder.TakePosition, SquadOrder.Flank, SquadOrder.FocusFire, SquadOrder.Guard];

    /// <summary>The stance a squadmate deploys in; null to carry out its orders as they are.</summary>
    public static SquadStance? StartingStance => null;

    /// <summary>
    ///     The stance squadmates get when the player picks <paramref name="picked" />, <paramref name="had" /> being theirs now:
    ///     that one, or none when all of them have it already.
    /// </summary>
    public static SquadStance? Picked(SquadStance picked, IReadOnlyCollection<SquadStance?> had) =>
        had.Count > 0 && had.All(stance => stance == picked) ? null : picked;

    /// <summary>The shape a position is taken in until the player picks one.</summary>
    public static SquadShape StartingShape => SquadShape.Line;

    /// <summary>
    ///     True if <paramref name="item" /> can be given in <paramref name="situation" />: its addressee takes it, the order is
    ///     one units carry out, and what the order needs is at the spot.
    /// </summary>
    public static bool Allows(WheelItem item, OrderSituation situation)
    {
        if (item.Order is not { } order)
            return situation.Addressed.TakesStance;
        return (item.Shape == null || situation.Several) && situation.CarriedOut.Contains(order) && situation.Addressed.TakesOrder(order, situation.EscortStranded) && order switch
        {
            SquadOrder.TakePosition => situation.Ground,
            SquadOrder.Flank or SquadOrder.FocusFire => situation.Enemy,
            SquadOrder.Guard => situation.Ward,
            _ => true
        };
    }
}
