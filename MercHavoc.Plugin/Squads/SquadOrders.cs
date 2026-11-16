using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     The player's orders to the deployed lancemates: an order goes to every lancemate still standing, or to the one
///     addressed (<see cref="Addressed" />). The order panel and its keys, and <c>merc squad order</c>, give them here.
/// </summary>
internal static class SquadOrders
{
    /// <summary>The unit id of the lancemate orders go to, or null for all of them.</summary>
    public static int? Addressed { get; private set; }

    /// <summary>The deployed lancemates that can take orders, in deployment order.</summary>
    private static IEnumerable<(int UnitId, AlliedUnit Ally)> Standing => SquadDeployment.Deployed.Where(d => !d.Ally.IsDestroyed);

    /// <summary>Gives <paramref name="order" /> to the addressed lancemate, or to all of them; returns how many took it.</summary>
    public static int Give(AllyOrder order)
    {
        if (Addressed != null && Standing.All(d => d.UnitId != Addressed))
            Addressed = null;
        var taking = Standing.Where(d => Addressed == null || d.UnitId == Addressed).ToList();
        foreach (var (_, ally) in taking)
            ally.Command(order);
        return taking.Count;
    }

    /// <summary>Addresses the lancemate <paramref name="unitId" />, or all of them for null.</summary>
    public static void Address(int? unitId) =>
        Addressed = unitId != null && Standing.Any(d => d.UnitId == unitId) ? unitId : null;

    /// <summary>Addresses the next lancemate still standing, after the last one all of them.</summary>
    public static void AddressNext()
    {
        var ids = Standing.Select(d => d.UnitId).ToList();
        var next = Addressed == null ? 0 : ids.IndexOf(Addressed.Value) + 1;
        Addressed = next < ids.Count ? ids[next] : null;
    }

    /// <summary>
    ///     The debug channel's way to the order keys: <paramref name="action" /> is an order or <c>next</c>, given to the
    ///     lancemate <paramref name="unitId" /> if named.
    /// </summary>
    public static string Give(string action, string? unitId)
    {
        if (unitId != null)
            Address(int.TryParse(unitId, out var id) && Standing.Any(d => d.UnitId == id)
                ? id
                : throw new CommandException($"No standing lancemate #{unitId}"));

        if (action.Equals("next", StringComparison.OrdinalIgnoreCase))
            AddressNext();
        else if (Enum.TryParse<AllyOrder>(action, true, out var order))
            Give(order);
        else
            throw new CommandException("Usage: merc squad order <follow|engage|hold|next> [unit-id]");

        var lines = SquadDeployment.Deployed.Select(d => $"#{d.UnitId} {d.Ally.State}").DefaultIfEmpty("No lancemates deployed");
        return $"Orders to {(Addressed == null ? "all" : $"#{Addressed}")}\n{string.Join("\n", lines)}";
    }
}
