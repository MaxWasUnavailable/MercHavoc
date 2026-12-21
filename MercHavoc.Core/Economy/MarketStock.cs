using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Economy;

/// <summary>
///     The market's stock as an outfit last saw it: the entries of its last restock with the counts left, the day of that
///     restock and the days between restocks it was drawn with. A new outfit's stock has never been drawn, so it is due on
///     day 1 and its first restock is restock 1.
/// </summary>
public sealed class MarketStock
{
    private readonly List<StockEntry> _entries;

    /// <summary>
    ///     Restores a stock drawn at the restock on <paramref name="restockDay" />, restocking every
    ///     <paramref name="restockDays" /> days; a restock day of 0 means it has never been drawn.
    /// </summary>
    /// <exception cref="ArgumentException">A drawn stock restocks less often than daily, or an entry has a count below zero.</exception>
    public MarketStock(int restockDay, int restockDays, IEnumerable<StockEntry> entries)
    {
        _entries = entries.ToList();
        if (restockDay > 0 && restockDays < 1)
            throw new ArgumentException("A drawn stock restocks every day or more", nameof(restockDays));
        if (_entries.FirstOrDefault(entry => entry.Count < 0) is { } negative)
            throw new ArgumentException($"The stock of '{negative.Key}' can't be negative", nameof(entries));
        RestockDay = restockDay;
        RestockDays = restockDays;
    }

    /// <summary>A stock that has never been drawn.</summary>
    public static MarketStock Undrawn() => new(0, 0, []);

    /// <summary>The day of the restock the entries were drawn at, or 0 if the stock has never been drawn.</summary>
    public int RestockDay { get; private set; }

    /// <summary>The days between restocks, or 0 if the stock has never been drawn.</summary>
    public int RestockDays { get; private set; }

    /// <summary>The number of the restock the entries were drawn at, restock 1 being on day 1; 0 if the stock has never been drawn.</summary>
    public int RestockNumber => RestockDay == 0 ? 0 : (RestockDay - 1) / RestockDays + 1;

    /// <summary>The entries, in the order they were drawn.</summary>
    public IReadOnlyList<StockEntry> Entries => _entries;

    /// <summary>
    ///     The number and day of the last restock on or before <paramref name="day" /> at a restock every
    ///     <paramref name="restockDays" /> days; restock 1 is on day 1.
    /// </summary>
    public static (int Number, CalendarDate Day) LastRestock(CalendarDate day, int restockDays)
    {
        var number = (day.Day - 1) / restockDays + 1;
        return (number, new CalendarDate((number - 1) * restockDays + 1));
    }

    /// <summary>
    ///     The first restock after <paramref name="today" /> and after the one the entries were drawn at, or null if the
    ///     stock has never been drawn.
    /// </summary>
    public CalendarDate? NextRestock(CalendarDate today) =>
        RestockDay == 0 ? null : new CalendarDate(((Math.Max(today.Day, RestockDay) - 1) / RestockDays + 1) * RestockDays + 1);

    /// <summary>The entry of the listing <paramref name="key" /> in the list <paramref name="list" />, or null.</summary>
    public StockEntry? Find(string list, string key) =>
        _entries.FirstOrDefault(entry => string.Equals(entry.List, list, StringComparison.OrdinalIgnoreCase) &&
                                         string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Replaces every entry with <paramref name="entries" />, drawn at the restock on <paramref name="day" />.</summary>
    internal void Restock(CalendarDate day, int restockDays, IEnumerable<StockEntry> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries);
        RestockDay = day.Day;
        RestockDays = restockDays;
    }

    /// <summary>
    ///     Keeps the entries as those of the restock on <paramref name="restock" />, the last one at a restock every
    ///     <paramref name="restockDays" /> days, or of the one they were drawn at if that is later; the next restock is the
    ///     first at the new interval after both.
    /// </summary>
    internal void Reschedule(CalendarDate restock, int restockDays)
    {
        RestockDay = Math.Max(RestockDay, restock.Day);
        RestockDays = restockDays;
    }

    /// <summary>Takes <paramref name="count" /> from the count left of <paramref name="entry" />.</summary>
    internal void Take(StockEntry entry, int count)
    {
        var index = _entries.IndexOf(entry);
        _entries[index] = entry with { Count = entry.Count - count };
    }
}
