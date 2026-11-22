using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Units;

/// <summary>What a refit costs: the days it takes and the Scrip per item fitted or removed.</summary>
/// <param name="Days">Days the unit is in work when a refit fits or removes any item.</param>
/// <param name="CostPerItem">Scrip per item fitted or removed.</param>
public sealed record RefitRates(int Days, int CostPerItem)
{
    /// <summary>Scrip a refit making <paramref name="change" /> costs.</summary>
    public int CostOf(LoadoutChange change) => CostPerItem * change.ItemCount;

    /// <summary>Days a refit making <paramref name="change" /> puts the unit in work: none when it fits and removes nothing.</summary>
    public int DaysFor(LoadoutChange change) => change.IsEmpty ? 0 : Days;
}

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

/// <summary>Why a refit was refused.</summary>
public enum RefitRefusal
{
    /// <summary>It wasn't: the refit was carried out.</summary>
    None,

    /// <summary>The unit is in work on another job.</summary>
    UnitInWork,

    /// <summary>The stock lacks items to fit.</summary>
    StockShortfall,

    /// <summary>The funds don't cover the cost.</summary>
    InsufficientFunds,

    /// <summary>The engineering bay has no room for another job.</summary>
    BaysBusy,

    /// <summary>The loadout removes, replaces or moves a locked item.</summary>
    LockedItems,

    /// <summary>The loadout fits a weapon on a removed weapon mount.</summary>
    RemovedMount
}

/// <summary>The outcome of refitting a unit. A refused refit changes nothing.</summary>
/// <param name="Unit">The unit refitted.</param>
/// <param name="Change">The items fitted and removed.</param>
/// <param name="Refusal">Why the refit was refused, or <see cref="RefitRefusal.None" />.</param>
/// <param name="Shortfall">Items the stock lacked, for <see cref="RefitRefusal.StockShortfall" />.</param>
/// <param name="Cost">Scrip the refit costs; charged only if it was carried out.</param>
/// <param name="Job">The job holding the unit until the refit is done, or null if it takes no time or was refused.</param>
public sealed record RefitOutcome(
    UnitInstance Unit,
    LoadoutChange Change,
    RefitRefusal Refusal,
    IReadOnlyList<GearStock> Shortfall,
    int Cost,
    RefitJob? Job)
{
    /// <summary>True if the refit was carried out.</summary>
    public bool Succeeded => Refusal == RefitRefusal.None;
}
