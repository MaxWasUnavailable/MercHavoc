using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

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

/// <summary>A variant the market sells as a unit.</summary>
/// <param name="Variant">The variant.</param>
/// <param name="Price">Scrip the market sells a unit of it for.</param>
public sealed record MarketVariant(Variant Variant, int Price);

/// <summary>
///     The market: buys and sells units and items for Scrip. An item's price is its research value (the resource cost
///     of the most expensive research note that unlocks it, at the rules' resource values) times its kind's factor, or
///     the rules' override for it. The market sells any amount; it buys at a fraction of the price, and a unit's
///     chassis at that fraction times the unit's condition. A chassis is bought bare; a variant comes with its loadout
///     fitted, priced at its chassis plus its items unless it fixes its own price. A sold unit's working locked items are sold
///     with it; its other fitted items go back to stock, so they can be sold separately or fitted elsewhere.
/// </summary>
/// <remarks>A refused trade throws <see cref="InvalidOperationException" /> with a player-facing message and changes nothing.</remarks>
public sealed class Market
{
    private readonly Dictionary<string, MarketItem> _items = new(StringComparer.OrdinalIgnoreCase);
    private readonly PricingRules _rules;
    private readonly Dictionary<string, MarketVariant> _variants = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Creates the market for <paramref name="items" /> and the <paramref name="variants" /> that appear on it; the
    ///     first basis for an identifier wins. A variant without a fixed price is sold only if its chassis and every
    ///     item it carries are traded; one with a fixed price only if the price is at least what the market pays for
    ///     its chassis and items, so buying it and selling the unit never makes Scrip.
    /// </summary>
    public Market(IEnumerable<PriceBasis> items, PricingRules rules, IEnumerable<Variant>? variants = null)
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

        var problems = new List<string>();
        foreach (var variant in (variants ?? []).Where(v => v.AppearsIn(VariantAvailability.Market) && !_variants.ContainsKey(v.Id)))
            if (Offer(variant, problems) is { } offer)
                _variants.Add(variant.Id, offer);
        Variants = _variants.Values.OrderBy(offer => offer.Variant.Name, StringComparer.OrdinalIgnoreCase).ToList();
        VariantProblems = problems;
    }

    /// <summary>The items the market trades, by kind and name.</summary>
    public IReadOnlyList<MarketItem> Items { get; }

    /// <summary>The variants the market sells, by name.</summary>
    public IReadOnlyList<MarketVariant> Variants { get; }

    /// <summary>Why variants that appear on the market aren't sold; a variant whose fixed price is 0 isn't sold by design and isn't listed.</summary>
    public IReadOnlyList<string> VariantProblems { get; }

    /// <summary>The variant with id <paramref name="id" /> on sale, or null if the market doesn't sell it.</summary>
    public MarketVariant? FindVariant(string id) => _variants.TryGetValue(id, out var found) ? found : null;

    /// <summary>The traded item with identifier <paramref name="item" />, or null if the market doesn't trade it.</summary>
    public MarketItem? Find(string item) => _items.TryGetValue(item, out var found) ? found : null;

    /// <summary>Scrip the market pays for <paramref name="item" />; never more than its price.</summary>
    public int SellPrice(MarketItem item) => Math.Min(item.Price, Round(item.Price * _rules.SellFraction));

    /// <summary>
    ///     Scrip the market pays for <paramref name="unit" />: its chassis at its condition plus its working locked items,
    ///     which are sold with it; null if it doesn't trade the chassis. A locked item on a destroyed section and an
    ///     untraded one add nothing.
    /// </summary>
    public int? SellPrice(UnitInstance unit) => Find(unit.Chassis) is { Kind: ContentKind.Vehicle } chassis
        ? Math.Min(chassis.Price, Round(chassis.Price * _rules.SellFraction * unit.Condition)) +
          unit.WorkingLockedItems.Sum(item => Find(item) is { } traded ? SellPrice(traded) : 0)
        : null;

    /// <summary>
    ///     What <paramref name="unit" /> is worth at market prices: its chassis plus each fitted item the market trades;
    ///     null if it doesn't trade the chassis.
    /// </summary>
    public int? Value(UnitInstance unit) => Find(unit.Chassis) is { Kind: ContentKind.Vehicle } chassis
        ? (int)Math.Min(int.MaxValue, chassis.Price + unit.Loadout.Items.Sum(item => (long)(Find(item)?.Price ?? 0)))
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

    /// <summary>Buys a unit of the variant <paramref name="id" />, undamaged and with its loadout fitted, named after the variant.</summary>
    /// <exception cref="InvalidOperationException">The outfit has ended, the market doesn't sell the variant, or the funds don't cover it.</exception>
    public UnitInstance BuyVariant(Company company, string id)
    {
        company.RequireRunning();
        var offer = FindVariant(id) ?? throw new InvalidOperationException($"The market doesn't sell the variant '{id}'.");
        var variant = offer.Variant;
        RequireFunds(company, offer.Price, $"A {variant.Name}");

        var unit = company.AddUnit(variant.Name, variant.Chassis, variant.Loadout, variant.Id, variant.Changes);
        company.Ledger.Record(company.Date, LedgerEntryKind.Purchase, -offer.Price, $"Bought unit {unit}");
        return unit;
    }

    /// <summary>Sells the unit <paramref name="unitId" /> with its locked items (<see cref="SellPrice(UnitInstance)" />); its other fitted items go back to stock.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The outfit has ended, has no such unit, the unit is in work, or the market doesn't trade its chassis.
    /// </exception>
    public LedgerEntry SellUnit(Company company, int unitId)
    {
        company.RequireRunning();
        var unit = company.Units.FirstOrDefault(u => u.Id == unitId) ?? throw new InvalidOperationException($"The outfit has no unit #{unitId}.");
        if (company.Timeline.JobOf(unit.Id) is { } job)
            throw new InvalidOperationException($"{unit} is in work until {Formats.Date(job.Completes)} and can't be sold.");
        var price = SellPrice(unit) ?? throw new InvalidOperationException($"The market doesn't trade {unit}'s chassis.");

        company.RemoveUnit(unit.Id);
        var fitted = unit.Changes.Unlocked(unit.Loadout).ToList();
        foreach (var item in fitted)
            company.Stock.Add(item, 1);
        var lockedCount = unit.Changes.Locked.Items.Count();
        var locked = lockedCount == 0 ? "" : $", with {lockedCount} locked item{(lockedCount == 1 ? "" : "s")}";
        var returned = fitted.Count == 0 ? "" : $"; {fitted.Count} fitted item{(fitted.Count == 1 ? "" : "s")} returned to stock";
        return company.Ledger.Record(company.Date, LedgerEntryKind.Sale, price,
            $"Sold unit {unit} ({Find(unit.Chassis)!.Name}, {unit.ConditionPercent}% condition{locked}){returned}");
    }

    // The variant on sale at its fixed price, or at its chassis's price plus that of each item it carries; null if it
    // isn't sold, with the reason in problems unless its fixed price is 0.
    private MarketVariant? Offer(Variant variant, List<string> problems)
    {
        var parts = variant.Loadout.Items.Prepend(variant.Chassis).Select(Find).ToList();
        var traded = parts.Where(part => part != null).Select(part => part!).ToList();
        if (variant.Price is { } fixedPrice)
        {
            if (fixedPrice == 0)
                return null;
            var resale = traded.Sum(part => (long)SellPrice(part));
            if (fixedPrice >= resale)
                return new MarketVariant(variant, fixedPrice);
            problems.Add($"Variant '{variant.Id}' isn't for sale: its price {fixedPrice} is below the {resale} the market pays for its chassis and items");
            return null;
        }

        if (traded.Count == parts.Count)
            return new MarketVariant(variant, (int)Math.Min(int.MaxValue, traded.Sum(part => (long)part.Price)));
        problems.Add($"Variant '{variant.Id}' isn't for sale: its chassis or one of its items isn't traded");
        return null;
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
            throw new InvalidOperationException($"{what} costs {Formats.Scrip(cost)}; the outfit has {Formats.Scrip(company.Funds)}.");
    }

    private static int ResearchValue(PriceBasis basis, IReadOnlyDictionary<string, int> values) =>
        basis.ResearchCosts
            .Select(note => note.Sum(cost => (values.TryGetValue(cost.Resource, out var value) ? value : 0) * cost.Amount))
            .DefaultIfEmpty(0)
            .Max();

    // A price rounded to the rules' step, at least one step; a value of zero stays zero, meaning not traded.
    private int Round(double value) =>
        value <= 0 ? 0 : Math.Max(_rules.RoundTo, (int)Math.Round(value / _rules.RoundTo, MidpointRounding.AwayFromZero) * _rules.RoundTo);
}
