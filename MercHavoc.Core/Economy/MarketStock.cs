using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Economy;

/// <summary>
///     The market's stock as an outfit last saw it: the entries of its last restock with the counts left, the number and day
///     of the last restock that came and the days between restocks. That restock is <see cref="Due" /> until its entries are
///     drawn. A new outfit's stock has never been drawn, so it is due on day 1 and its first restock is restock 1.
/// </summary>
public sealed class MarketStock
{
    private readonly List<StockEntry> _entries;

    /// <summary>
    ///     Restores a stock whose last restock was number <paramref name="restockNumber" /> on <paramref name="restockDay" />,
    ///     restocking every <paramref name="restockDays" /> days, with that restock still to be drawn if
    ///     <paramref name="due" /> gives the offers added to it; a restock day of 0 means the stock has never been drawn.
    /// </summary>
    /// <exception cref="ArgumentException">A drawn stock restocks less often than daily, or an entry has a count below zero.</exception>
    public MarketStock(int restockNumber, int restockDay, int restockDays, IEnumerable<StockEntry> entries, IReadOnlyDictionary<ListingKind, int>? due = null)
    {
        _entries = entries.ToList();
        if (restockDay > 0 && restockDays < 1)
            throw new ArgumentException("A drawn stock restocks every day or more", nameof(restockDays));
        if (_entries.FirstOrDefault(entry => entry.Count < 0) is { } negative)
            throw new ArgumentException($"The stock of '{negative.Key}' can't be negative", nameof(entries));
        RestockNumber = restockNumber;
        RestockDay = restockDay;
        RestockDays = restockDays;
        Due = due;
    }

    /// <summary>A stock that has never been drawn.</summary>
    public static MarketStock Undrawn() => new(0, 0, 0, []);

    /// <summary>
    ///     How many restocks have come, which is the last one's number and seeds its draw; 0 if the stock has never been
    ///     drawn. It only counts up, whatever the interval, so no two restocks of an outfit are drawn alike.
    /// </summary>
    public int RestockNumber { get; private set; }

    /// <summary>The day of the last restock that came, or 0 if the stock has never been drawn.</summary>
    public int RestockDay { get; private set; }

    /// <summary>The days between restocks, or 0 if the stock has never been drawn.</summary>
    public int RestockDays { get; private set; }

    /// <summary>The offers the outfit's base added to the last restock on its day, by kind, while its entries are still to be drawn; else null.</summary>
    public IReadOnlyDictionary<ListingKind, int>? Due { get; private set; }

    /// <summary>The entries, in the order they were drawn.</summary>
    public IReadOnlyList<StockEntry> Entries => _entries;

    /// <summary>
    ///     The first restock after <paramref name="today" /> and after the last one that came, or null if the stock has never
    ///     been drawn.
    /// </summary>
    public CalendarDate? NextRestock(CalendarDate today) =>
        RestockDay == 0 ? null : LastRestock(new CalendarDate(Math.Max(today.Day, RestockDay)), RestockDays).AddDays(RestockDays);

    /// <summary>The entry of the listing <paramref name="key" /> in the list <paramref name="list" />, or null.</summary>
    public StockEntry? Find(string list, string key) =>
        _entries.FirstOrDefault(entry => string.Equals(entry.List, list, StringComparison.OrdinalIgnoreCase) &&
                                         string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Replaces every entry with <paramref name="entries" />, those of the restock that was <see cref="Due" />.</summary>
    internal void Fill(IEnumerable<StockEntry> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries);
        Due = null;
    }

    /// <summary>
    ///     Lets the restocks up to <paramref name="day" /> come: the last of them is <see cref="Due" />, with
    ///     <paramref name="addedOffers" />. An interval of <paramref name="restockDays" /> days that <see cref="Reschedule" />
    ///     put off is taken from the first of them on. For a stock that has never been drawn the last of them is its first,
    ///     restock 1.
    /// </summary>
    internal void ComeTo(CalendarDate day, int restockDays, IReadOnlyDictionary<ListingKind, int> addedOffers)
    {
        if (RestockDay == 0)
        {
            RestockNumber = 1;
            RestockDay = LastRestock(day, restockDays).Day;
            RestockDays = restockDays;
            Due = addedOffers;
            return;
        }

        if (restockDays != RestockDays && NextRestock(new CalendarDate(RestockDay)) is { } next && next.Day <= day.Day)
        {
            Come(next, addedOffers);
            Reschedule(next, restockDays);
        }

        Come(day, addedOffers);
    }

    /// <summary>
    ///     Takes a restock every <paramref name="restockDays" /> days from <paramref name="today" /> on: the next one is the
    ///     first at that interval after today and after the last one that came. A shorter interval never moves the next
    ///     restock back: if the one at the old interval is sooner, it still comes and the new interval follows it
    ///     (<see cref="ComeTo" />). The entries, or the restock that is <see cref="Due" />, stay. Does nothing for a stock
    ///     that has never been drawn.
    /// </summary>
    internal void Reschedule(CalendarDate today, int restockDays)
    {
        if (RestockDay == 0)
            return;
        var from = new CalendarDate(Math.Max(today.Day, RestockDay));
        var last = LastRestock(from, restockDays);
        if (restockDays < RestockDays && last.Day + restockDays > NextRestock(from)!.Value.Day)
            return;
        RestockDay = Math.Max(RestockDay, last.Day);
        RestockDays = restockDays;
    }

    // Lets the restocks after the last one that came up to day come, and makes the last of them the one that is due.
    private void Come(CalendarDate day, IReadOnlyDictionary<ListingKind, int> addedOffers)
    {
        var last = LastRestock(day, RestockDays).Day;
        if (last <= RestockDay)
            return;
        RestockNumber += (last - LastRestock(new CalendarDate(RestockDay), RestockDays).Day) / RestockDays;
        RestockDay = last;
        Due = addedOffers;
    }

    // The day of the last restock on or before day at a restock every restockDays days from day 1 on.
    private static CalendarDate LastRestock(CalendarDate day, int restockDays) => new((day.Day - 1) / restockDays * restockDays + 1);

    /// <summary>Takes <paramref name="count" /> from the count left of <paramref name="entry" />.</summary>
    internal void Take(StockEntry entry, int count)
    {
        var index = _entries.IndexOf(entry);
        _entries[index] = entry with { Count = entry.Count - count };
    }
}
