using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Economy;

/// <summary>A restock that has come and whose entries are still to be drawn.</summary>
/// <param name="Number">Its number at the interval it came at, which seeds its draw.</param>
/// <param name="AddedOffers">The offers the outfit's base added on its day, by kind.</param>
public sealed record DueRestock(int Number, IReadOnlyDictionary<ListingKind, int> AddedOffers);

/// <summary>
///     The market's stock as an outfit last saw it: the entries of its last restock with the counts left, the day of the
///     last restock that came and the days between restocks. That restock is <see cref="Due" /> until its entries are
///     drawn. A new outfit's stock has never been drawn, so it is due on day 1 and its first restock is restock 1.
/// </summary>
public sealed class MarketStock
{
    private readonly List<StockEntry> _entries;

    /// <summary>
    ///     Restores a stock whose last restock was on <paramref name="restockDay" />, restocking every
    ///     <paramref name="restockDays" /> days, with that restock still <paramref name="due" /> if given; a restock day of 0
    ///     means it has never been drawn.
    /// </summary>
    /// <exception cref="ArgumentException">A drawn stock restocks less often than daily, or an entry has a count below zero.</exception>
    public MarketStock(int restockDay, int restockDays, IEnumerable<StockEntry> entries, DueRestock? due = null)
    {
        _entries = entries.ToList();
        if (restockDay > 0 && restockDays < 1)
            throw new ArgumentException("A drawn stock restocks every day or more", nameof(restockDays));
        if (_entries.FirstOrDefault(entry => entry.Count < 0) is { } negative)
            throw new ArgumentException($"The stock of '{negative.Key}' can't be negative", nameof(entries));
        RestockDay = restockDay;
        RestockDays = restockDays;
        Due = due;
    }

    /// <summary>A stock that has never been drawn.</summary>
    public static MarketStock Undrawn() => new(0, 0, []);

    /// <summary>The day of the last restock that came, or 0 if the stock has never been drawn.</summary>
    public int RestockDay { get; private set; }

    /// <summary>The days between restocks, or 0 if the stock has never been drawn.</summary>
    public int RestockDays { get; private set; }

    /// <summary>The last restock that came while its entries are still to be drawn, or null.</summary>
    public DueRestock? Due { get; private set; }

    /// <summary>The number of the restock on <see cref="RestockDay" />, restock 1 being on day 1; 0 if the stock has never been drawn.</summary>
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
    ///     The first restock after <paramref name="today" /> and after the last one that came, or null if the stock has never
    ///     been drawn.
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
        Due = null;
    }

    /// <summary>
    ///     Lets the restocks up to <paramref name="day" /> come: the last of them is <see cref="Due" />, with
    ///     <paramref name="addedOffers" />. An interval of <paramref name="restockDays" /> days that <see cref="Reschedule" />
    ///     put off is taken from the first of them on. Does nothing for a stock that has never been drawn.
    /// </summary>
    internal void ComeTo(CalendarDate day, int restockDays, IReadOnlyDictionary<ListingKind, int> addedOffers)
    {
        if (RestockDay == 0)
            return;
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
        var last = LastRestock(from, restockDays).Day;
        if (restockDays < RestockDays && last.Day + restockDays > NextRestock(from)!.Value.Day)
            return;
        RestockDay = Math.Max(RestockDay, last.Day);
        RestockDays = restockDays;
    }

    // Makes the last restock up to day the one that is due, if it is later than the last one that came.
    private void Come(CalendarDate day, IReadOnlyDictionary<ListingKind, int> addedOffers)
    {
        var (number, last) = LastRestock(day, RestockDays);
        if (last.Day <= RestockDay)
            return;
        RestockDay = last.Day;
        Due = new DueRestock(number, addedOffers);
    }

    /// <summary>Takes <paramref name="count" /> from the count left of <paramref name="entry" />.</summary>
    internal void Take(StockEntry entry, int count)
    {
        var index = _entries.IndexOf(entry);
        _entries[index] = entry with { Count = entry.Count - count };
    }
}
