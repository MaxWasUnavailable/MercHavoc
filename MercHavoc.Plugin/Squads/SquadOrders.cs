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
///     same way and never to the escorted units. The order panel and its keys, <c>merc squad order</c> and
///     <c>merc squad stance</c>, give them here.
/// </summary>
internal static class SquadOrders
{
    private static readonly List<int> StandingIds = [];
    private static Addressee _chosen;

    /// <summary>Whom orders go to now: the addressee chosen last while it can take orders (<see cref="OrderAddressing.Resolve" />).</summary>
    public static Addressee Addressed => OrderAddressing.Resolve(_chosen, Standing(), EscortGroup.AnyOnWay);

    /// <summary>Gives <paramref name="order" /> to the addressee; returns how many took it.</summary>
    public static int Give(AiOrder order)
    {
        var addressed = Addressed;
        if (!addressed.TakesOrder(ToSquadOrder(order), EscortGroup.AnyStranded))
            return 0;
        if (addressed.IsEscort)
            return EscortGroup.OrderAll(order == AiOrder.Follow);

        var taking = Squadmates(addressed);
        foreach (var ally in taking)
            ally.Command(order);
        return taking.Count;
    }

    /// <summary>Has the addressee carry out its orders in <paramref name="stance" />, or as they are for null; returns how many took it.</summary>
    public static int Give(Stance? stance)
    {
        var addressed = Addressed;
        if (!addressed.TakesStance)
            return 0;

        var taking = Squadmates(addressed);
        foreach (var ally in taking)
            ally.Stance = stance;
        return taking.Count;
    }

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

    private static List<AiVehicle> Squadmates(Addressee addressed) =>
        SquadDeployment.Deployed.Where(d => !d.Ally.IsDestroyed && (addressed.IsAll || d.UnitId == addressed.UnitId)).Select(d => d.Ally).ToList();

    private static string Report()
    {
        var lines = SquadDeployment.Deployed.Select(d => $"#{d.UnitId} {d.Ally.State}, stance {d.Ally.Stance?.ToString() ?? "none"}").DefaultIfEmpty("No squadmates deployed");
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

    private static SquadOrder ToSquadOrder(AiOrder order) => order switch
    {
        AiOrder.Follow => SquadOrder.Follow,
        AiOrder.Engage => SquadOrder.Engage,
        _ => SquadOrder.Hold
    };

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
