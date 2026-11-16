using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Economy;

/// <summary>An amount of one of the game's research resources.</summary>
/// <param name="Resource">The resource's name.</param>
/// <param name="Amount">How much of it.</param>
public sealed record ResourceAmount(string Resource, int Amount);

/// <summary>What a game item's price is derived from.</summary>
/// <param name="Item">The game's identifier for the item.</param>
/// <param name="Name">The item's display name.</param>
/// <param name="Kind">What the item is.</param>
/// <param name="ResearchCosts">The resource cost of each research note that unlocks the item.</param>
public sealed record PriceBasis(string Item, string Name, ContentKind Kind, IReadOnlyList<IReadOnlyList<ResourceAmount>> ResearchCosts);

/// <summary>How the market prices items.</summary>
/// <param name="ResourceValues">Scrip per unit of each research resource, by resource name; other resources are worth nothing.</param>
/// <param name="KindFactors">The factor on an item's research value per kind of item; a kind without one isn't traded.</param>
/// <param name="RoundTo">Prices are rounded to a multiple of this, and are at least this.</param>
/// <param name="SellFraction">The fraction of its price the market pays for an item.</param>
/// <param name="Overrides">Prices by item identifier that replace the derived ones; 0 takes an item off the market.</param>
public sealed record PricingRules(
    IReadOnlyDictionary<string, int> ResourceValues,
    IReadOnlyDictionary<ContentKind, double> KindFactors,
    int RoundTo,
    double SellFraction,
    IReadOnlyDictionary<string, int> Overrides);

/// <summary>An item the market trades.</summary>
/// <param name="Item">The game's identifier for the item.</param>
/// <param name="Name">The item's display name.</param>
/// <param name="Kind">What the item is; a vehicle is traded as a unit of that chassis.</param>
/// <param name="Price">Scrip the market sells it for.</param>
public sealed record MarketItem(string Item, string Name, ContentKind Kind, int Price);

/// <summary>
///     The market: buys and sells units and items for Scrip. An item's price is its research value (the resource cost
///     of the most expensive research note that unlocks it, at the rules' resource values) times its kind's factor, or
///     the rules' override for it. The market sells any amount; it buys at a fraction of the price, and a unit's
///     chassis at that fraction times the unit's condition. Units are bought bare; a sold unit's fitted items go back to
///     stock, so they can be sold separately or fitted elsewhere.
/// </summary>
/// <remarks>A refused trade throws <see cref="InvalidOperationException" /> with a player-facing message and changes nothing.</remarks>
public sealed class Market
{
    private readonly Dictionary<string, MarketItem> _items = new(StringComparer.OrdinalIgnoreCase);
    private readonly PricingRules _rules;

    /// <summary>Creates the market for <paramref name="items" />; the first basis for an identifier wins.</summary>
    public Market(IEnumerable<PriceBasis> items, PricingRules rules)
    {
        _rules = rules;
        var overrides = new Dictionary<string, int>(rules.Overrides.ToDictionary(o => o.Key, o => o.Value), StringComparer.OrdinalIgnoreCase);
        var values = new Dictionary<string, int>(rules.ResourceValues.ToDictionary(v => v.Key, v => v.Value), StringComparer.OrdinalIgnoreCase);
        foreach (var basis in items)
        {
            if (_items.ContainsKey(basis.Item) || !rules.KindFactors.TryGetValue(basis.Kind, out var factor))
                continue;
            var price = overrides.TryGetValue(basis.Item, out var fixedPrice) ? fixedPrice : Round(ResearchValue(basis, values) * factor);
            if (price > 0)
                _items.Add(basis.Item, new MarketItem(basis.Item, basis.Name, basis.Kind, price));
        }

        Items = _items.Values.OrderBy(item => item.Kind).ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The items the market trades, by kind and name.</summary>
    public IReadOnlyList<MarketItem> Items { get; }

    /// <summary>The traded item with identifier <paramref name="item" />, or null if the market doesn't trade it.</summary>
    public MarketItem? Find(string item) => _items.TryGetValue(item, out var found) ? found : null;

    /// <summary>Scrip the market pays for <paramref name="item" />; never more than its price.</summary>
    public int SellPrice(MarketItem item) => Math.Min(item.Price, Round(item.Price * _rules.SellFraction));

    /// <summary>Scrip the market pays for <paramref name="unit" />'s chassis at its condition, or null if it doesn't trade the chassis.</summary>
    public int? SellPrice(UnitInstance unit) => Find(unit.Chassis) is { Kind: ContentKind.Vehicle } chassis
        ? Math.Min(chassis.Price, Round(chassis.Price * _rules.SellFraction * unit.Condition))
        : null;

    /// <summary>Buys <paramref name="count" /> of the item <paramref name="item" /> into stock.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The outfit has ended, the item isn't traded as gear, the cost or the stock would be too large, or the funds
    ///     don't cover it.
    /// </exception>
    public LedgerEntry Buy(Company company, string item, int count)
    {
        RequireCount(count);
        company.RequireRunning();
        var gear = Gear(item);
        var what = $"{count}x {gear.Name}";
        var cost = RequireWithinLimit((long)gear.Price * count, what);
        RequireWithinLimit((long)company.Stock.Count(gear.Item) + count, what);
        RequireFunds(company, cost, $"Buying {what}");

        company.Stock.Add(gear.Item, count);
        return company.Ledger.Record(company.Date, LedgerEntryKind.Purchase, -cost, $"Bought {what}");
    }

    /// <summary>Sells <paramref name="count" /> of the item <paramref name="item" /> from stock.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The outfit has ended, the item isn't traded as gear, the stock holds fewer, or the funds would be too large.
    /// </exception>
    public LedgerEntry Sell(Company company, string item, int count)
    {
        RequireCount(count);
        company.RequireRunning();
        var gear = Gear(item);
        var held = company.Stock.Count(gear.Item);
        if (held < count)
            throw new InvalidOperationException($"The outfit has {held}x {gear.Name} in stock, not {count}.");
        var what = $"{count}x {gear.Name}";
        var payout = RequireWithinLimit((long)SellPrice(gear) * count, what);
        RequireWithinLimit((long)company.Funds + payout, what);

        company.Stock.Add(gear.Item, -count);
        return company.Ledger.Record(company.Date, LedgerEntryKind.Sale, payout, $"Sold {what}");
    }

    /// <summary>Buys a unit of chassis <paramref name="chassis" />, undamaged and with nothing fitted, named after the chassis.</summary>
    /// <exception cref="InvalidOperationException">The outfit has ended, the item isn't a traded chassis, or the funds don't cover it.</exception>
    public UnitInstance BuyUnit(Company company, string chassis)
    {
        company.RequireRunning();
        var item = Find(chassis) ?? throw NotTraded(chassis);
        if (item.Kind != ContentKind.Vehicle)
            throw new InvalidOperationException($"{item.Name} isn't a chassis; buy it as gear.");
        RequireFunds(company, item.Price, $"A {item.Name}");

        var unit = company.AddUnit(item.Name, item.Item);
        company.Ledger.Record(company.Date, LedgerEntryKind.Purchase, -item.Price, $"Bought unit {unit}");
        return unit;
    }

    /// <summary>Sells the unit <paramref name="unitId" />; its fitted items go back to stock.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The outfit has ended, has no such unit, the unit is the selected one or in work, or the market doesn't trade its chassis.
    /// </exception>
    public LedgerEntry SellUnit(Company company, int unitId)
    {
        company.RequireRunning();
        var unit = company.Units.FirstOrDefault(u => u.Id == unitId) ?? throw new InvalidOperationException($"The outfit has no unit #{unitId}.");
        if (unit == company.SelectedUnit)
            throw new InvalidOperationException($"{unit} is the selected unit; select another unit before selling it.");
        if (company.Timeline.JobOf(unit.Id) is { } job)
            throw new InvalidOperationException($"{unit} is in work until day {job.Completes.Day} and can't be sold.");
        var price = SellPrice(unit) ?? throw new InvalidOperationException($"The market doesn't trade {unit}'s chassis.");

        company.RemoveUnit(unit.Id);
        var fitted = unit.Loadout.Items.ToList();
        foreach (var item in fitted)
            company.Stock.Add(item, 1);
        var returned = fitted.Count == 0 ? "" : $"; {fitted.Count} fitted item{(fitted.Count == 1 ? "" : "s")} returned to stock";
        return company.Ledger.Record(company.Date, LedgerEntryKind.Sale, price,
            $"Sold unit {unit} ({Find(unit.Chassis)!.Name}, {unit.Condition.ToString("0%", CultureInfo.InvariantCulture)} condition){returned}");
    }

    private MarketItem Gear(string item)
    {
        var gear = Find(item) ?? throw NotTraded(item);
        return gear.Kind == ContentKind.Vehicle ? throw new InvalidOperationException($"{gear.Name} is a chassis; it is traded as a unit.") : gear;
    }

    private static InvalidOperationException NotTraded(string item) => new($"The market doesn't trade '{item}'.");

    private static void RequireCount(int count)
    {
        if (count < 1)
            throw new ArgumentOutOfRangeException(nameof(count), count, "At least one item must be traded");
    }

    // An amount of Scrip or items that fits the counts the outfit keeps.
    private static int RequireWithinLimit(long amount, string what) =>
        amount <= int.MaxValue ? (int)amount : throw new InvalidOperationException($"{what} is too many to trade at once.");

    private static void RequireFunds(Company company, int cost, string what)
    {
        if (company.Funds < cost)
            throw new InvalidOperationException($"{what} costs {Scrip(cost)}; the outfit has {Scrip(company.Funds)}.");
    }

    private static string Scrip(int amount) => $"{amount.ToString("N0", CultureInfo.InvariantCulture)} Scrip";

    private static int ResearchValue(PriceBasis basis, IReadOnlyDictionary<string, int> values) =>
        basis.ResearchCosts
            .Select(note => note.Sum(cost => (values.TryGetValue(cost.Resource, out var value) ? value : 0) * cost.Amount))
            .DefaultIfEmpty(0)
            .Max();

    // A price rounded to the rules' step, at least one step; a value of zero stays zero, meaning not traded.
    private int Round(double value) =>
        value <= 0 ? 0 : Math.Max(_rules.RoundTo, (int)Math.Round(value / _rules.RoundTo, MidpointRounding.AwayFromZero) * _rules.RoundTo);
}
