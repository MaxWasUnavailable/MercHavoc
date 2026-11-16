using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Units;

/// <summary>The items an outfit keeps in stock, counted per item. Items fitted to units are not in stock.</summary>
public sealed class Stock
{
    private readonly Dictionary<string, int> _counts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a stock holding <paramref name="items" />; entries for the same item add up.</summary>
    /// <exception cref="ArgumentException">An entry has a count below zero.</exception>
    public Stock(IEnumerable<GearStock> items)
    {
        foreach (var item in items)
        {
            if (item.Count < 0)
                throw new ArgumentException($"Stock of '{item.Item}' can't be negative", nameof(items));
            Add(item.Item, item.Count);
        }
    }

    /// <summary>The items in stock with their counts.</summary>
    public IReadOnlyList<GearStock> Items => _counts.Where(entry => entry.Value > 0).Select(entry => new GearStock(entry.Key, entry.Value)).ToList();

    /// <summary>How many of <paramref name="item" /> are in stock.</summary>
    public int Count(string item) => _counts.TryGetValue(item, out var count) ? count : 0;

    internal void Add(string item, int count)
    {
        if (count != 0)
            _counts[item] = Count(item) + count;
    }
}
