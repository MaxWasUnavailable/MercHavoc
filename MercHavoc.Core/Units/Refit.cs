using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Units;

/// <summary>What a refit costs: the days it takes and the Scrip per item fitted or removed.</summary>
/// <param name="Days">Days a refit takes when it fits or removes any item.</param>
/// <param name="CostPerItem">Scrip per item fitted or removed.</param>
public sealed record RefitRates(int Days, int CostPerItem);

/// <summary>The items a refit fits and removes, counted per item. Moving an item to another mount changes neither.</summary>
/// <param name="Fitted">Items taken from stock.</param>
/// <param name="Removed">Items returned to stock.</param>
public sealed record LoadoutChange(IReadOnlyList<GearStock> Fitted, IReadOnlyList<GearStock> Removed)
{
    /// <summary>The number of items fitted and removed.</summary>
    public int ItemCount => Fitted.Sum(item => item.Count) + Removed.Sum(item => item.Count);

    /// <summary>True if no item is fitted or removed.</summary>
    public bool IsEmpty => ItemCount == 0;

    /// <summary>The change from <paramref name="from" /> to <paramref name="to" />.</summary>
    public static LoadoutChange Between(UnitLoadout from, UnitLoadout to)
    {
        var deltas = from.Items.Concat(to.Items)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(item => (Item: item, Delta: to.Count(item) - from.Count(item)))
            .ToList();
        return new LoadoutChange(
            deltas.Where(d => d.Delta > 0).Select(d => new GearStock(d.Item, d.Delta)).ToList(),
            deltas.Where(d => d.Delta < 0).Select(d => new GearStock(d.Item, -d.Delta)).ToList());
    }
}

/// <summary>The outcome of refitting a unit.</summary>
/// <param name="Unit">The unit refitted.</param>
/// <param name="Change">The items fitted and removed.</param>
/// <param name="Shortfall">Items the stock lacked; if there are any, the refit was refused and nothing changed.</param>
/// <param name="Cost">Scrip charged.</param>
/// <param name="Advance">The days the refit took, or null if it took none.</param>
public sealed record RefitOutcome(UnitInstance Unit, LoadoutChange Change, IReadOnlyList<GearStock> Shortfall, int Cost, CalendarAdvance? Advance)
{
    /// <summary>True if the refit was carried out.</summary>
    public bool Succeeded => Shortfall.Count == 0;
}
