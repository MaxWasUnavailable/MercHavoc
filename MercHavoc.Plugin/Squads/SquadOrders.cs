using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Orders;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Contracts;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     The player's orders to the deployed squadmates and the escorted units (<see cref="OrderAddressing" />): an order
///     goes to every squadmate still standing, to the one addressed, or to the escorted units on their way when they are
///     addressed, which follow or wait (<see cref="EscortGroup.OrderAll" />) and don't engage. A stance goes to squadmates the
///     same way and never to the escorted units, and stays when another order is given. The order wheel, the order panel, the
///     squad keys and the debug channel give them here.
/// </summary>
internal static class SquadOrders
{
    private static readonly SquadOrder[] Every = (SquadOrder[])Enum.GetValues(typeof(SquadOrder));
    private static readonly List<int> StandingIds = [];
    private static Addressee _chosen;

    /// <summary>Raised when squadmates take an order or a stance.</summary>
    public static event Action<WheelItem, IReadOnlyList<(int UnitId, AiVehicle Ally)>>? Given;

    /// <summary>True while a squadmate in the fight or an escorted unit on its way can be given orders.</summary>
    public static bool AnyoneListens
    {
        get
        {
            foreach (var (_, ally) in SquadDeployment.Deployed)
                if (!ally.IsDestroyed && !ally.IsStoodDown)
                    return true;
            return EscortGroup.AnyOnWay;
        }
    }

    /// <summary>
    ///     Set by the debug channel to have every order given, those units don't carry out yet too, which then act on what the
    ///     order comes down to (<see cref="UnitOrder.Drive" />).
    /// </summary>
    public static bool GivesEvery { get; set; }

    /// <summary>The orders that can be given (<see cref="SquadOrderRules.CarriedOut" />).</summary>
    public static IReadOnlyCollection<SquadOrder> CarriedOut => GivesEvery ? Every : SquadOrderRules.CarriedOut;

    /// <summary>Whom orders go to now: the addressee chosen last while it can take orders (<see cref="OrderAddressing.Resolve" />).</summary>
    public static Addressee Addressed => OrderAddressing.Resolve(_chosen, Standing(), EscortGroup.AnyOnWay);

    /// <summary>True while <paramref name="addressee" /> can take orders (<see cref="OrderAddressing.Stands" />).</summary>
    public static bool Stands(Addressee addressee) => OrderAddressing.Stands(addressee, Standing(), EscortGroup.AnyOnWay);

    /// <summary>Gives <paramref name="order" /> to the addressee; returns how many took it.</summary>
    public static int Give(AiOrder order) => Give(UnitOrder.Of(order));

    /// <summary>Gives <paramref name="order" /> to the addressee; returns how many took it.</summary>
    public static int Give(UnitOrder order)
    {
        var addressed = Addressed;
        var given = OrderTerms.Of(order.Kind);
        if (!CarriedOut.Contains(given) || !addressed.TakesOrder(given, EscortGroup.AnyStranded))
            return 0;
        if (addressed.IsEscort)
            return EscortGroup.OrderAll(given == SquadOrder.Follow);

        var taking = Squadmates(addressed);
        foreach (var (_, ally) in taking)
            ally.Command(order);
        return Taken(WheelItem.Of(given), taking);
    }

    /// <summary>Has the addressee carry out its orders in <paramref name="stance" />, or as they are for null; returns how many took it.</summary>
    public static int Give(Stance? stance)
    {
        var addressed = Addressed;
        if (!addressed.TakesStance)
            return 0;

        var taking = Squadmates(addressed);
        foreach (var (_, ally) in taking)
            ally.Stance = stance;
        return OrderTerms.Of(stance) is { } given ? Taken(WheelItem.Of(given), taking) : taking.Count;
    }

    /// <summary>
    ///     Gives the addressee <paramref name="stance" />, or takes it away when all of them have it already
    ///     (<see cref="SquadOrderRules.Picked" />); returns how many took it.
    /// </summary>
    public static int Pick(SquadStance stance) =>
        Give(OrderTerms.Of(SquadOrderRules.Picked(stance, Squadmates(Addressed).Select(squadmate => OrderTerms.Of(squadmate.Ally.Stance)).ToList())));

    /// <summary>Addresses <paramref name="addressee" />; orders go to all of them while it can't take orders.</summary>
    public static void Address(Addressee addressee) => _chosen = addressee;

    /// <summary>Addresses the next in the cycle: each squadmate still standing, the escorted units on their way, then all.</summary>
    public static void AddressNext() => _chosen = OrderAddressing.Next(_chosen, Standing(), EscortGroup.AnyOnWay);

    /// <summary>
    ///     The debug channel's way to the order keys: <paramref name="action" /> is an order or <c>next</c>, given to
    ///     <paramref name="addressee" /> if named (a squadmate's unit id or <c>escort</c>).
    /// </summary>
    public static string Give(string action, string? addressee)
    {
        if (addressee != null)
            Address(Named(addressee));

        if (action.Equals("next", StringComparison.OrdinalIgnoreCase))
            AddressNext();
        else if (Enum.TryParse<AiOrder>(action, true, out var order))
            Give(order);
        else
            throw new CommandException("Usage: merc squad order <follow|engage|hold|next> [unit-id|escort]");

        return Report();
    }

    /// <summary>
    ///     The debug channel's way to the stances: <paramref name="stance" /> by name, or <c>none</c>, given to
    ///     <paramref name="addressee" /> if named (a squadmate's unit id).
    /// </summary>
    public static string GiveStance(string stance, string? addressee)
    {
        if (addressee != null)
            Address(Named(addressee));

        if (stance.Equals("none", StringComparison.OrdinalIgnoreCase))
            Give((Stance?)null);
        else if (Enum.TryParse<Stance>(stance, true, out var named))
            Give(named);
        else
            throw new CommandException("Usage: merc squad stance <aggressive|defensive|evasive|none> [unit-id]");
        return Report();
    }

    /// <summary>The squadmates still standing that orders to <paramref name="addressed" /> go to.</summary>
    public static List<(int UnitId, AiVehicle Ally)> Squadmates(Addressee addressed) =>
        SquadDeployment.Deployed.Where(d => !d.Ally.IsDestroyed && (addressed.IsAll || d.UnitId == addressed.UnitId)).ToList();

    private static int Taken(WheelItem given, IReadOnlyList<(int UnitId, AiVehicle Ally)> by)
    {
        if (by.Count > 0)
            Given?.Invoke(given, by);
        return by.Count;
    }

    private static string Report()
    {
        var lines = SquadDeployment.Deployed.Select(d => $"#{d.UnitId} {OrderReadout.Name(OrderTerms.Of(d.Ally.Given.Kind))} ({d.Ally.State}), stance {d.Ally.Stance?.ToString() ?? "none"}").DefaultIfEmpty("No squadmates deployed");
        return $"Orders to {Addressed}\n{string.Join("\n", lines)}\nEscort: {EscortGroup.Status()}";
    }

    private static Addressee Named(string addressee)
    {
        if (addressee.Equals("escort", StringComparison.OrdinalIgnoreCase))
            return EscortGroup.AnyOnWay ? Addressee.Escort : throw new CommandException("No escorted unit on its way");
        return int.TryParse(addressee, out var id) && Standing().Contains(id)
            ? Addressee.Squadmate(id)
            : throw new CommandException($"No standing squadmate #{addressee}");
    }

    // The unit ids of the deployed squadmates that can take orders, in deployment order.
    private static List<int> Standing()
    {
        StandingIds.Clear();
        foreach (var (unitId, ally) in SquadDeployment.Deployed)
            if (!ally.IsDestroyed)
                StandingIds.Add(unitId);
        return StandingIds;
    }
}
