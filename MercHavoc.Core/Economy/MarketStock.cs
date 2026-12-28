using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Economy;

/// <summary>
///     The market's stock as an outfit last saw it: the number and day of the last restock that came, the days between
///     restocks, and for each sector drawn since then its entries with the counts left. A sector is drawn when the outfit
///     first uses its market after a restock. A new outfit's first restock is restock 1, due on day 1.
/// </summary>
public sealed class MarketStock
{
    private static readonly IReadOnlyDictionary<ListingKind, int> NoOffers = new Dictionary<ListingKind, int>();

    private readonly Dictionary<string, List<StockEntry>> _sectors;

    /// <summary>
    ///     Restores a stock whose last restock was number <paramref name="restockNumber" /> on <paramref name="restockDay" />,
    ///     restocking every <paramref name="restockDays" /> days, with the entries of the <paramref name="sectors" /> drawn
    ///     since, by sector id, and the offers added to it; a restock day of 0 means no restock has come.
    /// </summary>
    /// <exception cref="ArgumentException">A drawn stock restocks less often than daily, or an entry has a count below zero.</exception>
    public MarketStock(int restockNumber, int restockDay, int restockDays, IEnumerable<KeyValuePair<string, IReadOnlyList<StockEntry>>> sectors,
        IReadOnlyDictionary<ListingKind, int>? addedOffers = null)
    {
        _sectors = sectors.ToDictionary(sector => sector.Key, sector => sector.Value.ToList());
        if (restockDay > 0 && restockDays < 1)
            throw new ArgumentException("A drawn stock restocks every day or more", nameof(restockDays));
        if (_sectors.Values.SelectMany(entries => entries).FirstOrDefault(entry => entry.Count < 0) is { } negative)
            throw new ArgumentException($"The stock of '{negative.Key}' can't be negative", nameof(sectors));
        RestockNumber = restockNumber;
        RestockDay = restockDay;
        RestockDays = restockDays;
        AddedOffers = addedOffers ?? NoOffers;
    }

    /// <summary>A stock that has never been drawn.</summary>
    public static MarketStock Undrawn() => new(0, 0, 0, []);

    /// <summary>
    ///     How many restocks have come, which is the last one's number and seeds its draws; 0 if the stock has never been
    ///     drawn. It only counts up, whatever the interval, so no two restocks of an outfit are drawn alike.
    /// </summary>
    public int RestockNumber { get; private set; }

    /// <summary>The day of the last restock that came, or 0 if the stock has never been drawn.</summary>
    public int RestockDay { get; private set; }

    /// <summary>The days between restocks, or 0 if the stock has never been drawn.</summary>
    public int RestockDays { get; private set; }

    /// <summary>The offers the outfit's base added to the last restock on its day, by kind.</summary>
    public IReadOnlyDictionary<ListingKind, int> AddedOffers { get; private set; }

    /// <summary>The entries of each sector drawn since the last restock, by sector id, in the order they were drawn.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<StockEntry>> Sectors =>
        _sectors.ToDictionary(sector => sector.Key, sector => (IReadOnlyList<StockEntry>)sector.Value);

    /// <summary>True when the sector <paramref name="sector" /> has been drawn since the last restock.</summary>
    public bool IsDrawn(string sector) => _sectors.ContainsKey(sector);

    /// <summary>The entries of the sector <paramref name="sector" />, in the order they were drawn; none until it is drawn.</summary>
    public IReadOnlyList<StockEntry> EntriesIn(string sector) => _sectors.TryGetValue(sector, out var entries) ? entries : [];

    /// <summary>
    ///     The first restock after <paramref name="today" /> and after the last one that came, or null if the stock has never
    ///     been drawn.
    /// </summary>
    public CalendarDate? NextRestock(CalendarDate today) =>
        RestockDay == 0 ? null : LastRestock(new CalendarDate(Math.Max(today.Day, RestockDay)), RestockDays).AddDays(RestockDays);

    /// <summary>The entry of the listing <paramref name="key" /> in the list <paramref name="list" /> of the sector <paramref name="sector" />, or null.</summary>
    public StockEntry? Find(string sector, string list, string key) =>
        EntriesIn(sector).FirstOrDefault(entry => string.Equals(entry.List, list, StringComparison.OrdinalIgnoreCase) &&
                                                  string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Gives the sector <paramref name="sector" /> the entries <paramref name="entries" /> of the last restock.</summary>
    internal void Fill(string sector, IEnumerable<StockEntry> entries) => _sectors[sector] = entries.ToList();

    /// <summary>
    ///     Lets the restocks up to <paramref name="day" /> come: no sector is drawn any more, and the last of them has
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
            AddedOffers = addedOffers;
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
    ///     (<see cref="ComeTo" />). The entries stay. Does nothing for a stock that has never been drawn.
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

    // Lets the restocks after the last one that came up to day come.
    private void Come(CalendarDate day, IReadOnlyDictionary<ListingKind, int> addedOffers)
    {
        var last = LastRestock(day, RestockDays).Day;
        if (last <= RestockDay)
            return;
        RestockNumber += (last - LastRestock(new CalendarDate(RestockDay), RestockDays).Day) / RestockDays;
        RestockDay = last;
        AddedOffers = addedOffers;
        _sectors.Clear();
    }

    // The day of the last restock on or before day at a restock every restockDays days from day 1 on.
    private static CalendarDate LastRestock(CalendarDate day, int restockDays) => new((day.Day - 1) / restockDays * restockDays + 1);

    /// <summary>Takes <paramref name="count" /> from the count left of <paramref name="entry" /> in the sector <paramref name="sector" />.</summary>
    internal void Take(string sector, StockEntry entry, int count)
    {
        var entries = _sectors[sector];
        entries[entries.IndexOf(entry)] = entry with { Count = entry.Count - count };
    }
}
