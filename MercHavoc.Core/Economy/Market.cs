using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Items;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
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
/// <param name="Type">The game's name of its type, such as Ballistic or Tracked, or null without one.</param>
public sealed record PriceBasis(string Item, string Name, ContentKind Kind, IReadOnlyList<IReadOnlyList<ResourceAmount>> ResearchCosts, string? Type = null);

/// <summary>How the market prices items.</summary>
/// <param name="ResourceValues">Scrip per unit of each research resource, by resource name; other resources are worth nothing.</param>
/// <param name="KindFactors">The factor on an item's research value per kind of item; a kind without one isn't traded.</param>
/// <param name="RoundTo">Prices are rounded to a multiple of this, and are at least this.</param>
/// <param name="SellFraction">The fraction of its price the market pays for an item.</param>
/// <param name="Overrides">Prices by item identifier that replace the derived ones; 0 takes an item off the market.</param>
/// <param name="PieceSetFactor">The share of its chassis's price a full set of plain chassis pieces costs.</param>
public sealed record PricingRules(
    IReadOnlyDictionary<string, int> ResourceValues,
    IReadOnlyDictionary<ContentKind, double> KindFactors,
    int RoundTo,
    double SellFraction,
    IReadOnlyDictionary<string, int> Overrides,
    double PieceSetFactor = 1)
{
    /// <summary>How prices differ by sector.</summary>
    public SectorMarketRules Sectors { get; init; } = SectorMarketRules.None;
}

/// <summary>An item the market trades.</summary>
/// <param name="Item">The game's identifier for the item.</param>
/// <param name="Name">The item's display name.</param>
/// <param name="Kind">What the item is; a vehicle is traded as a unit of that chassis.</param>
/// <param name="Price">Its price in Scrip.</param>
/// <param name="Base">The base item of an item variant, by the game's identifier; null for any other item.</param>
/// <param name="Listed">Whether its content offers it for sale; the market buys it either way.</param>
/// <param name="Type">The game's name of its type, or null without one.</param>
public sealed record MarketItem(string Item, string Name, ContentKind Kind, int Price, string? Base = null, bool Listed = true, string? Type = null);

/// <summary>A variant the market prices as a unit.</summary>
/// <param name="Variant">The variant.</param>
/// <param name="Price">The price of a unit of it in Scrip.</param>
public sealed record MarketVariant(Variant Variant, int Price);

/// <summary>
///     The market: buys and sells units and items for Scrip. An item's price is its research value (the resource cost
///     of the most expensive research note that unlocks it, at the rules' resource values) times its kind's factor, or
///     the rules' override for it; an item variant has its fixed price or its base item's price times its factor. The
///     market sells its basics in any amount and its offers as far as their counts go, from the outfit's stock
///     (<see cref="Company.Market" />, drawn by <see cref="Restock" />), and a faction's stock to an outfit in its favour
///     at a discount (<see cref="FactionStocks" />); it buys anything it trades, in any amount, at a
///     fraction of the price, and a unit's chassis at that fraction times the unit's condition. Sales never add to the
///     offers. A chassis is bought bare; a variant comes with its loadout fitted, priced at its chassis plus its items
///     unless it fixes its own price. A sold unit's working locked items are sold with it; its other fitted items go back
///     to stock, so they can be sold separately or fitted elsewhere.
///     The offers, the faction stock for sale and what is paid (<see cref="BuyPrice" />, <see cref="SellPrice(MarketItem)" />)
///     go by its <see cref="Place" />; list prices, basics and what it trades are the same everywhere.
/// </summary>
/// <remarks>A refused trade throws <see cref="InvalidOperationException" /> with a player-facing message and changes nothing.</remarks>
public sealed class Market
{
    /// <summary>The id of the outfit setting that holds the days between restocks.</summary>
    public const string RestockDaysSetting = "market.restockDays";

    private const string UnitSale = "Sold unit ";

    private readonly HashSet<string> _basics;
    private readonly Dictionary<string, Listing> _byKey;
    private readonly HashSet<string> _exclusive;
    private readonly Dictionary<string, MarketItem> _items = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _listed;
    private readonly Func<string, int> _piecesPerSet;
    private readonly PricingRules _rules;
    private readonly Dictionary<string, MarketVariant> _variants = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Creates the market for <paramref name="items" />, their checked <paramref name="itemVariants" /> and the
    ///     <paramref name="variants" />; the first basis for an identifier wins. An item variant priced by factor is traded
    ///     only if its base item is. A variant without a fixed price is priced only if its chassis and every item it
    ///     carries are traded; one with a fixed price only if the price is at least what the market pays for its chassis
    ///     and items, so buying it and selling the unit never makes Scrip. <paramref name="piecesPerSet" /> gives the
    ///     chassis pieces that assemble a unit of a chassis, which share its set's price; one without it. Each of the
    ///     <paramref name="factions" /> with a <see cref="Faction.Market" /> has a stock of its own.
    /// </summary>
    public Market(IEnumerable<PriceBasis> items, PricingRules rules, IEnumerable<Variant>? variants = null, IEnumerable<ItemVariant>? itemVariants = null,
        StockRules? stock = null, Func<string, int>? piecesPerSet = null, IEnumerable<Faction>? factions = null)
    {
        _rules = rules;
        _piecesPerSet = piecesPerSet ?? (_ => 1);
        Stock = stock ?? StockRules.None;
        var overrides = new Dictionary<string, int>(rules.Overrides.ToDictionary(o => o.Key, o => o.Value), StringComparer.OrdinalIgnoreCase);
        var values = new Dictionary<string, int>(rules.ResourceValues.ToDictionary(v => v.Key, v => v.Value), StringComparer.OrdinalIgnoreCase);
        var kinds = new Dictionary<string, ContentKind>(StringComparer.OrdinalIgnoreCase);
        foreach (var basis in items)
        {
            if (kinds.ContainsKey(basis.Item) || !rules.KindFactors.TryGetValue(basis.Kind, out var factor))
                continue;
            kinds.Add(basis.Item, basis.Kind);
            var price = overrides.TryGetValue(basis.Item, out var fixedPrice) ? fixedPrice : Round(ResearchValue(basis, values) * factor);
            if (price > 0)
                _items.Add(basis.Item, new MarketItem(basis.Item, basis.Name, basis.Kind, price, Type: basis.Type));
        }

        var problems = new List<string>();
        foreach (var itemVariant in itemVariants ?? [])
            if (Offer(itemVariant, kinds, problems) is { } item)
                _items.Add(item.Item, item);
        Items = Listing(_items.Values.Where(Offerable));

        var stockBuilds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var variant in (variants ?? []).Where(v => !_variants.ContainsKey(v.Id)))
            if (Offer(variant, problems) is { } offer)
            {
                _variants.Add(variant.Id, offer);
                if (Offerable(offer) && variant.IsPlain && !stockBuilds.ContainsKey(variant.Chassis))
                    stockBuilds.Add(variant.Chassis, variant.Id);
            }
        Variants = _variants.Values.Where(Offerable).OrderBy(offer => offer.Variant.Name, StringComparer.OrdinalIgnoreCase).ToList();

        Listings = MakeListings(new HashSet<string>(stockBuilds.Values, StringComparer.OrdinalIgnoreCase));
        _byKey = Listings.ToDictionary(listing => listing.Key, StringComparer.OrdinalIgnoreCase);
        _listed = new HashSet<string>(_byKey.Keys, StringComparer.OrdinalIgnoreCase);
        Basics = Stock.Basics.Where(_listed.Contains).ToList();
        _basics = new HashSet<string>(Basics, StringComparer.OrdinalIgnoreCase);
        problems.AddRange(Stock.Basics.Where(basic => !_listed.Contains(basic)).Select(basic => $"Basic '{basic}' isn't for sale"));
        FactionStocks = (factions ?? []).Where(faction => faction.Market != null).Select(faction => MakeFactionStock(faction, problems)).ToList();
        _exclusive = new HashSet<string>(FactionStocks.SelectMany(faction => faction.Exclusive), StringComparer.OrdinalIgnoreCase);
        Problems = problems;
    }

    /// <summary>The rules its stock is drawn by.</summary>
    public StockRules Stock { get; }

    /// <summary>Where it is; <see cref="MarketPlace.Nowhere" /> unless made by <see cref="At" />.</summary>
    public MarketPlace Place { get; private set; } = MarketPlace.Nowhere;

    /// <summary>This market at <paramref name="place" />.</summary>
    public Market At(MarketPlace place)
    {
        var market = (Market)MemberwiseClone();
        market.Place = place;
        return market;
    }

    /// <summary>
    ///     What the market can offer, graded and weighed for the stock draw: the items and bare chassis in <see cref="Items" />,
    ///     the variants in <see cref="Variants" /> and the plain pieces of each traded chassis.
    /// </summary>
    public IReadOnlyList<Listing> Listings { get; }

    /// <summary>The keys of the stock rules' basics that are among the <see cref="Listings" />: always sold, in any amount.</summary>
    public IReadOnlyList<string> Basics { get; }

    /// <summary>The stocks of the factions that have one, each drawn from its own pool.</summary>
    public IReadOnlyList<FactionStock> FactionStocks { get; }

    /// <summary>
    ///     The general pools the offers are drawn from, by kind: the <see cref="Listings" /> less the <see cref="Basics" />
    ///     and the builds a faction sells only in its own stock.
    /// </summary>
    public IReadOnlyDictionary<ListingKind, IReadOnlyList<Listing>> Pools()
    {
        var byKind = Listings.Where(listing => !IsBasic(listing.Key) && !_exclusive.Contains(listing.Key)).ToLookup(listing => listing.Kind);
        return Enum.GetValues(typeof(ListingKind)).Cast<ListingKind>().ToDictionary(kind => kind, kind => (IReadOnlyList<Listing>)byKind[kind].ToList());
    }

    /// <summary>
    ///     The items the market can offer, by kind and name, each followed by its item variants; item variants whose base
    ///     item can't be offered come last of their kind.
    /// </summary>
    public IReadOnlyList<MarketItem> Items { get; }

    /// <summary>The variants the market can offer, by name.</summary>
    public IReadOnlyList<MarketVariant> Variants { get; }

    /// <summary>Why item variants aren't traded and variants aren't for sale; a variant whose fixed price is 0 isn't for sale by design and has no entry.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>True if <paramref name="key" /> is one of the <see cref="Basics" />.</summary>
    public bool IsBasic(string key) => _basics.Contains(key);

    /// <summary>
    ///     The general offer of <paramref name="company" />'s stock here for the listing <paramref name="key" />, with the
    ///     count left; null if it isn't among the offers or the market no longer offers it.
    /// </summary>
    public StockEntry? Offer(Company company, string key) =>
        _listed.Contains(key) && company.Market.Find(Place.Sector, StockEntry.Offers, key) is { } entry ? entry : null;

    /// <summary>
    ///     The entry of <paramref name="company" />'s stock here for the listing <paramref name="key" /> in the stock of the
    ///     faction <paramref name="factionId" />, with the count left; null if the faction doesn't hold the sector, the key
    ///     isn't among them or the faction's pool no longer has it.
    /// </summary>
    public StockEntry? FactionOffer(Company company, string factionId, string key) =>
        Place.IsHeldBy(factionId) && FactionStockOf(factionId) is { } stock &&
        stock.Pool.Any(listing => string.Equals(listing.Key, key, StringComparison.OrdinalIgnoreCase))
            ? company.Market.Find(Place.Sector, stock.List, key)
            : null;

    /// <summary>
    ///     Whether the market sells the listing <paramref name="key" /> to <paramref name="company" /> now: a basic, or a
    ///     general offer with a count left; from a faction's stock (<paramref name="from" />), an entry with a count left
    ///     while the outfit has access to it. Every purchase asks this.
    /// </summary>
    public bool Sells(Company company, string key, FactionAccess? from = null) =>
        from == null
            ? IsBasic(key) || Offer(company, key) is { Count: > 0 }
            : from.Reputation.HasMarketAccess(from.FactionId) && FactionOffer(company, from.FactionId, key) is { Count: > 0 };

    /// <summary>The <see cref="Basics" /> as shelf entries, sold in any amount.</summary>
    public IReadOnlyList<ShelfEntry> BasicsShelf() =>
        Basics.Select(key => Shelved(ShelfEntry.Basics, key, BuyPrice(key)!.Value, null, ShelfState.ForSale)).ToList();

    /// <summary>The general offers of <paramref name="company" />'s stock here the market still offers, in the order they were drawn, sold out at none left.</summary>
    public IReadOnlyList<ShelfEntry> OffersShelf(Company company) =>
        company.Market.EntriesIn(Place.Sector)
            .Where(entry => entry.List == StockEntry.Offers && _listed.Contains(entry.Key))
            .Select(entry => Shelved(entry.List, entry.Key, BuyPrice(entry.Key)!.Value, entry.Count, entry.Count == 0 ? ShelfState.SoldOut : ShelfState.ForSale))
            .ToList();

    /// <summary>
    ///     The faction stocks of <paramref name="company" /> that <paramref name="reputation" /> shows: of the sector's holder
    ///     those with entries, each with the entries its pool still has, locked without access, else sold out at none left;
    ///     of any other faction without entries.
    /// </summary>
    public IReadOnlyList<FactionShelf> FactionShelves(Company company, Reputation reputation) =>
        FactionStocks
            .Where(stock => reputation.SeesMarketStock(stock.Faction.Id))
            .Select(stock => new FactionShelf(stock.Faction, company.Market.EntriesIn(Place.Sector)
                .Where(entry => entry.List == stock.List && FactionOffer(company, stock.List, entry.Key) != null)
                .Select(entry => Shelved(entry.List, entry.Key, BuyPrice(entry.Key, true)!.Value, entry.Count,
                    !reputation.HasMarketAccess(stock.Faction.Id) ? ShelfState.Locked
                    : entry.Count == 0 ? ShelfState.SoldOut
                    : ShelfState.ForSale))
                .ToList(), Place.IsHeldBy(stock.Faction.Id)))
            .Where(shelf => shelf.Entries.Count > 0 || !shelf.SoldHere)
            .ToList();

    private ShelfEntry Shelved(string list, string key, int price, int? count, ShelfState state) =>
        new(list, key, _byKey[key].Kind, price, PriceOf(key)!.Value, count, state);

    /// <summary>
    ///     Draws the stock of <paramref name="company" /> here (<see cref="Draw" />) unless it has been since the last restock
    ///     up to today, with the offers the base added on that restock's day. A new outfit's first restock is
    ///     restock 1. Restocks come every <see cref="Company.RestockInterval" /> days from day 1. A stock at another interval
    ///     keeps its entries and takes that one from today on (<see cref="MarketStock.Reschedule" />). Nothing changes for an
    ///     outfit that has ended.
    /// </summary>
    /// <returns>True if the stock was drawn or took the outfit's interval.</returns>
    /// <exception cref="InvalidOperationException">The outfit has no restock interval among its settings.</exception>
    public bool Restock(Company company, int ceiling)
    {
        if (company.HasEnded)
            return false;
        var stock = company.Market;
        var before = stock.RestockDays;
        stock.ComeTo(company.Date, company.RestockInterval(), company.Base.AddedOffers);
        stock.Reschedule(company.Date, company.RestockInterval());
        if (stock.IsDrawn(Place.Sector))
            return stock.RestockDays != before;
        Draw(company, ceiling);
        return true;
    }

    /// <summary>
    ///     Draws the next restock of <paramref name="company" />'s stock now (<see cref="Draw" />), after any that has come;
    ///     the stock is kept until the restock after that. For testing.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended or has no restock interval among its settings.</exception>
    public void RestockNext(Company company, int ceiling)
    {
        company.RequireRunning();
        Restock(company, ceiling);
        company.Market.ComeTo(company.Market.NextRestock(company.Date)!.Value, company.RestockInterval(), company.Base.AddedOffers);
        Draw(company, ceiling);
    }

    // Draws the last restock of company's stock here: the general offers (StockDraw.Offers), with those the base added,
    // from the Pools at the contract ceiling, leaning towards the holder's gear and what the sector has more of, and the
    // entries of each faction's stock from its pool, where its exclusive builds weigh more and grades don't apply. Every
    // faction's are drawn, so they are there when the sector changes hands.
    private void Draw(Company company, int ceiling)
    {
        var stocked = company.Market;
        var offers = StockDraw.Offers(Pools(), Stock.WithSlots(Place.Market.Slots).WithMore(stocked.AddedOffers), ceiling, company.ChassisPieces,
            company.FoundingSeed, stocked.RestockNumber, Place.Sector,
            listing => Place.Market.WeightOf(listing) * (IsHoldersGear(listing.Key) ? _rules.Sectors.HolderWeight : 1));
        var factions = FactionStocks.SelectMany(stock => StockDraw.Draw(stock.Pool, Stock.FactionStock.Slots,
            listing => stock.Exclusive.Contains(listing.Key) ? Stock.FactionStock.ExclusiveWeight : 1, listing => Stock.Quantity(listing.Kind, listing.Grade),
            StockDraw.Random(company.FoundingSeed, stocked.RestockNumber, stock.List, Place.Sector), stock.List));
        stocked.Fill(Place.Sector, offers.Concat(factions));
    }

    /// <summary>True when <paramref name="key" /> is what the holder of the sector fields or carries (<see cref="FactionStock.Gear" />).</summary>
    public bool IsHoldersGear(string key) => FactionStocks.Any(stock => Place.IsHeldBy(stock.Faction.Id) && stock.Gear.Contains(key));

    /// <summary>The priced variant with id <paramref name="id" />, or null if the market doesn't price it.</summary>
    public MarketVariant? FindVariant(string id) => _variants.TryGetValue(id, out var found) ? found : null;

    /// <summary>The traded item with identifier <paramref name="item" />, or null if the market doesn't trade it.</summary>
    public MarketItem? Find(string item) => _items.TryGetValue(item, out var found) ? found : null;

    /// <summary>Scrip the market pays for <paramref name="item" /> here; never more than its list price.</summary>
    public int SellPrice(MarketItem item) => SellPrice(item, Place.Contested);

    // What the market pays for item in a contested sector or another one. Weapons sell for more in a contested one.
    private int SellPrice(MarketItem item, bool contested) =>
        Math.Min(item.Price, Scaled(item.Price, _rules.SellFraction, contested ? WeaponFactor(item.Kind == ContentKind.Equipment) : 1));

    private double WeaponFactor(bool isWeapon) => isWeapon ? _rules.Sectors.ContestedWeapons : 1;

    /// <summary>
    ///     Scrip the market pays for <paramref name="unit" />: its chassis at its condition plus its working locked items,
    ///     which are sold with it; null if it doesn't trade the chassis. A locked item on a destroyed section and an
    ///     untraded one add nothing. The price is the same in every sector.
    /// </summary>
    public int? SellPrice(UnitInstance unit) => Find(unit.Chassis) is { Kind: ContentKind.Vehicle } chassis
        ? Math.Min(chassis.Price, Round(chassis.Price * _rules.SellFraction * unit.Condition)) +
          unit.WorkingLockedItems.Sum(item => Find(item) is { } traded ? SellPrice(traded, false) : 0)
        : null;

    /// <summary>
    ///     The price of a plain chassis piece of <paramref name="chassis" />: the piece set factor of the chassis's price,
    ///     shared by the pieces of a set; null if the market doesn't trade the chassis.
    /// </summary>
    public int? PiecePrice(string chassis) => Find(chassis) is { Kind: ContentKind.Vehicle } traded
        ? Round(traded.Price * _rules.PieceSetFactor / Math.Max(1, _piecesPerSet(traded.Item)))
        : null;

    /// <summary>
    ///     Scrip the market pays for a chassis piece of <paramref name="chassis" />, plain or of a variant: the sell fraction
    ///     of the plain piece's price; null if the market doesn't trade the chassis.
    /// </summary>
    public int? PieceSellPrice(string chassis) => PiecePrice(chassis) is { } price ? Math.Min(price, Round(price * _rules.SellFraction)) : null;

    /// <summary>The list price of <paramref name="key" />: an item's, a variant's or a plain chassis piece's; null if the market doesn't price it.</summary>
    public int? PriceOf(string key) =>
        ListingKeys.Piece(key) is { } chassis ? PiecePrice(chassis)
        : ListingKeys.Variant(key) is { } variant ? FindVariant(variant)?.Price
        : Find(key)?.Price;

    /// <summary>
    ///     What the listing <paramref name="key" /> costs here. A basic has its list price everywhere. An offer that is the
    ///     holder's gear costs less by the holder's discount, an entry of the holder's stock (<paramref name="fromFaction" />)
    ///     by the faction discount instead, and a weapon costs more in a contested sector. The price is rounded and never
    ///     below what any market pays for the listing (for a variant, its chassis and items); null if the market doesn't
    ///     price it.
    /// </summary>
    public int? BuyPrice(string key, bool fromFaction = false)
    {
        if (PriceOf(key) is not { } price)
            return null;
        if (!fromFaction && IsBasic(key))
            return price;
        var discount = fromFaction ? Stock.FactionStock.Discount : IsHoldersGear(key) ? _rules.Sectors.HolderDiscount : 0;
        var contested = Place.Contested ? WeaponFactor(Find(key)?.Kind == ContentKind.Equipment) : 1;
        var resale = ListingKeys.Piece(key) is { } chassis ? PieceSellPrice(chassis)!.Value
            : ListingKeys.Variant(key) is { } variant ? Resale(FindVariant(variant)!.Variant)
            : SellPrice(Find(key)!, true);
        return Math.Max(Scaled(price, 1 - discount, contested), Math.Min(price, resale));
    }

    /// <summary>
    ///     What <paramref name="unit" /> is worth at market prices: its chassis plus each fitted item the market trades;
    ///     null if it doesn't trade the chassis.
    /// </summary>
    public int? Value(UnitInstance unit) => Find(unit.Chassis) is { Kind: ContentKind.Vehicle } chassis
        ? (int)Math.Min(int.MaxValue, chassis.Price + unit.Loadout.Items.Sum(item => (long)(Find(item)?.Price ?? 0)))
        : null;

    /// <summary>
    ///     Buys <paramref name="count" /> of the item <paramref name="item" /> into stock, taking them from its offer
    ///     unless it is a basic, or from the faction stock <paramref name="from" />, at its <see cref="BuyPrice" />.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     The outfit has ended, the item isn't gear the market sells (<see cref="Sells" />) or has fewer left, the cost or
    ///     the stock would be too large, or the funds don't cover it.
    /// </exception>
    public LedgerEntry Buy(Company company, string item, int count, FactionAccess? from = null)
    {
        RequireCount(count);
        company.RequireRunning();
        var gear = Gear(item);
        var entry = RequireInStock(company, gear.Item, Offerable(gear), gear.Name, count, from);
        var what = Formats.Counted(gear.Name, count);
        var cost = RequireWithinLimit((long)PriceFrom(from, gear.Item, gear.Price) * count, what);
        RequireWithinLimit((long)company.Stock.Count(gear.Item) + count, what);
        RequireFunds(company, cost, $"Buying {what}");

        Take(company, entry, count);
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
            throw new InvalidOperationException($"The outfit has {held} {gear.Name} in stock, not {count}.");
        var what = Formats.Counted(gear.Name, count);
        var payout = RequireWithinLimit((long)SellPrice(gear) * count, what);
        RequireWithinLimit((long)company.Funds + payout, what);

        company.Stock.Add(gear.Item, -count);
        return company.Ledger.Record(company.Date, LedgerEntryKind.Sale, payout, $"Sold {what}");
    }

    /// <summary>
    ///     Buys <paramref name="count" /> plain chassis pieces of <paramref name="chassis" /> from their offer, or from the
    ///     faction stock <paramref name="from" />, at their <see cref="BuyPrice" />.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///     The outfit has ended, the market doesn't trade the chassis, its pieces aren't on offer (<see cref="Sells" />) or
    ///     have fewer left, the cost is too large, or the funds don't cover it.
    /// </exception>
    public LedgerEntry BuyPieces(Company company, string chassis, int count, FactionAccess? from = null)
    {
        RequireCount(count);
        company.RequireRunning();
        var item = Find(chassis) ?? throw NotTraded(chassis);
        var price = PiecePrice(chassis) ?? throw new InvalidOperationException($"{item.Name} has no chassis pieces.");
        var key = ListingKeys.OfPiece(item.Item);
        var entry = RequireInStock(company, key, true, item.Name, count, from);
        var what = Formats.Counted($"{item.Name} piece", count);
        var cost = RequireWithinLimit((long)PriceFrom(from, key, price) * count, what);
        RequireFunds(company, cost, $"Buying {what}");

        Take(company, entry, count);
        company.ChassisPieces.Add(new ChassisPiece(item.Item), count);
        return company.Ledger.Record(company.Date, LedgerEntryKind.Purchase, -cost, $"Bought {what}");
    }

    /// <summary>Sells <paramref name="count" /> chassis pieces of <paramref name="piece" /> from stock at <see cref="PieceSellPrice" />.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The outfit has ended, the market doesn't trade the chassis, the stock holds fewer, or the funds would be too large.
    /// </exception>
    public LedgerEntry SellPieces(Company company, ChassisPiece piece, int count)
    {
        RequireCount(count);
        company.RequireRunning();
        var payout = PieceSellPrice(piece.Chassis) ?? throw NotTraded(piece.Chassis);
        var name = (piece.Variant is { } variant ? FindVariant(variant)?.Variant.Name : null) ?? Find(piece.Chassis)!.Name;
        var held = company.ChassisPieces.Count(piece);
        if (held < count)
            throw new InvalidOperationException($"The outfit has {Formats.Count(held, $"{name} piece")} in stock, not {count}.");
        var what = Formats.Counted($"{name} piece", count);
        var total = RequireWithinLimit((long)payout * count, what);
        RequireWithinLimit((long)company.Funds + total, what);

        company.ChassisPieces.Add(piece, -count);
        return company.Ledger.Record(company.Date, LedgerEntryKind.Sale, total, $"Sold {what}");
    }

    /// <summary>
    ///     Buys a unit of chassis <paramref name="chassis" />, undamaged and with nothing fitted, named after the chassis;
    ///     from its offer or the faction stock <paramref name="from" />, at its <see cref="BuyPrice" />.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended, the item isn't a chassis the market sells (<see cref="Sells" />), or the funds don't cover it.</exception>
    public UnitInstance BuyUnit(Company company, string chassis, FactionAccess? from = null)
    {
        company.RequireRunning();
        var item = Find(chassis) ?? throw NotTraded(chassis);
        if (item.Kind != ContentKind.Vehicle)
            throw new InvalidOperationException($"{item.Name} isn't a chassis; buy it as gear.");
        var entry = RequireInStock(company, item.Item, Offerable(item), item.Name, 1, from);
        var price = PriceFrom(from, item.Item, item.Price);
        RequireFunds(company, price, $"A {item.Name}");

        Take(company, entry, 1);
        var unit = company.AddUnit(item.Name, item.Item);
        company.Ledger.Record(company.Date, LedgerEntryKind.Purchase, -price, $"Bought unit {unit}");
        return unit;
    }

    /// <summary>
    ///     Buys a unit of the variant <paramref name="id" />, undamaged and with its loadout fitted, named after the variant;
    ///     from its offer or the faction stock <paramref name="from" />, at its <see cref="BuyPrice" />.
    /// </summary>
    /// <exception cref="InvalidOperationException">The outfit has ended, the market doesn't sell the variant (<see cref="Sells" />), or the funds don't cover it.</exception>
    public UnitInstance BuyVariant(Company company, string id, FactionAccess? from = null)
    {
        company.RequireRunning();
        var offer = FindVariant(id) ?? throw new InvalidOperationException($"The market doesn't sell the variant '{id}'.");
        var variant = offer.Variant;
        var key = ListingKeys.OfVariant(variant.Id);
        var entry = RequireInStock(company, key, Offerable(offer), variant.Name, 1, from);
        var price = PriceFrom(from, key, offer.Price);
        RequireFunds(company, price, $"A {variant.Name}");

        Take(company, entry, 1);
        var unit = company.AddUnit(variant.Name, variant.Chassis, variant.Loadout, variant.Id, variant.Changes);
        company.Ledger.Record(company.Date, LedgerEntryKind.Purchase, -price, $"Bought unit {unit}");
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
            throw new InvalidOperationException($"{unit} is in work until {Formats.Day(job.Completes)} and can't be sold.");
        var price = SellPrice(unit) ?? throw new InvalidOperationException($"The market doesn't trade {unit}'s chassis.");

        company.RemoveUnit(unit.Id);
        var fitted = unit.Changes.Unlocked(unit.Loadout).ToList();
        foreach (var item in fitted)
            company.Stock.Add(item, 1);
        var lockedCount = unit.Changes.Locked.Items.Count();
        var locked = lockedCount == 0 ? "" : $", with {lockedCount} locked item{(lockedCount == 1 ? "" : "s")}";
        var returned = fitted.Count == 0 ? "" : $"; {fitted.Count} fitted item{(fitted.Count == 1 ? "" : "s")} returned to stock";
        return company.Ledger.Record(company.Date, LedgerEntryKind.Sale, price,
            $"{UnitSale}{unit} ({Find(unit.Chassis)!.Name}, hull {unit.ConditionPercent}%{locked}){returned}");
    }

    /// <summary>True if <paramref name="entry" /> is the sale of a unit (<see cref="SellUnit" />).</summary>
    internal static bool IsUnitSale(LedgerEntry entry) =>
        entry.Kind == LedgerEntryKind.Sale && entry.Description.StartsWith(UnitSale, StringComparison.Ordinal);

    // What the market can offer: its listings and pools follow these. Prices, and what the market buys, don't depend on them.
    private static bool Offerable(MarketItem item) => item.Listed;

    private static bool Offerable(MarketVariant offer) => offer.Variant.AppearsIn(VariantAvailability.Market);

    // Refuses a purchase of count of the listing key that the stock of company doesn't cover: a listing the market can't
    // offer, one that is neither a basic nor among the offers, or an offer with fewer left. From a faction's stock, one
    // that isn't among its entries or that the outfit's standing doesn't show, and one it shows but doesn't open. Returns
    // the entry to take from, or null for a basic. The stock refusals are the bare labels "Not in stock", "Locked",
    // "Sold out" and "2 left".
    private StockEntry? RequireInStock(Company company, string key, bool offerable, string name, int count, FactionAccess? from)
    {
        if (!offerable)
            throw new InvalidOperationException($"The market doesn't sell {name}.");
        if (from == null && IsBasic(key))
            return null;
        var entry = (from == null ? Offer(company, key)
                        : from.Reputation.SeesMarketStock(from.FactionId) ? FactionOffer(company, from.FactionId, key) : null)
                    ?? throw new InvalidOperationException("Not in stock");
        if (from != null && !from.Reputation.HasMarketAccess(from.FactionId))
            throw new InvalidOperationException("Locked");
        if (entry.Count == 0)
            throw new InvalidOperationException("Sold out");
        return entry.Count >= count ? entry : throw new InvalidOperationException($"{entry.Count} left");
    }

    private int PriceFrom(FactionAccess? from, string key, int price) => BuyPrice(key, from != null) ?? price;

    private FactionStock? FactionStockOf(string factionId) => FactionStocks.FirstOrDefault(stock => stock.Faction.Id == factionId);

    // The stock of faction: its catalogue variants on the market, the item variants they carry and its offers, with the
    // variants of its exclusive tiers. An offer that isn't a listing is a problem.
    private FactionStock MakeFactionStock(Faction faction, List<string> problems)
    {
        var market = faction.Market!;
        var byKey = _byKey;
        var catalogue = faction.Units.Where(unit => unit.Variant is { } id && byKey.ContainsKey(ListingKeys.OfVariant(id))).ToList();
        var carried = catalogue.SelectMany(unit => FindVariant(unit.Variant!)!.Variant.Loadout.Items).Where(item => Find(item) is { Base: not null } && byKey.ContainsKey(item));
        problems.AddRange(market.Offers.Where(key => !byKey.ContainsKey(key)).Select(key => $"Faction '{faction.Id}' offer '{key}' isn't for sale"));
        var keys = catalogue.Select(unit => ListingKeys.OfVariant(unit.Variant!)).Concat(carried).Concat(market.Offers.Where(byKey.ContainsKey))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        var exclusive = catalogue.Where(unit => unit.Tier >= market.ExclusiveFromTier).Select(unit => ListingKeys.OfVariant(unit.Variant!))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pool = keys.Select(key => byKey[key]).ToList();
        var gear = catalogue.SelectMany(unit => FindVariant(unit.Variant!)!.Variant.Loadout.Items).Concat(pool.Select(listing => listing.Key))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new FactionStock(faction, pool, exclusive, gear);
    }

    private void Take(Company company, StockEntry? entry, int count)
    {
        if (entry != null)
            company.Market.Take(Place.Sector, entry, count);
    }

    // The items, variants and pieces the market can offer, each at its grade and rarity.
    private IReadOnlyList<Listing> MakeListings(HashSet<string> stockBuilds)
    {
        var weights = new Dictionary<string, double>(Stock.Weights.ToDictionary(w => w.Key, w => w.Value), StringComparer.OrdinalIgnoreCase);
        var items = Items.Select(item => Make(item.Item, KindOf(item), item.Price, item.Base == null ? 1 : Stock.ItemVariantRarity, item.Base));
        var variants = Variants.Select(offer => Make(ListingKeys.OfVariant(offer.Variant.Id), ListingKind.Unit, offer.Price,
            stockBuilds.Contains(offer.Variant.Id) ? 1 : Stock.VariantRarity, offer.Variant.Chassis));
        var pieces = _items.Values.Where(item => item.Kind == ContentKind.Vehicle).OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .Select(chassis => Make(ListingKeys.OfPiece(chassis.Item), ListingKind.Piece, chassis.Price, 1, chassis.Item));
        return items.Concat(variants).Concat(pieces).ToList();

        Listing Make(string key, ListingKind kind, int price, double rarity, string? source) =>
            new(key, kind, Stock.Grade(kind, price), weights.TryGetValue(key, out var weight) ? weight : rarity, source, Find(source ?? key)?.Type);
    }

    private static ListingKind KindOf(MarketItem item) => item.Kind switch
    {
        ContentKind.Vehicle => ListingKind.Unit,
        ContentKind.Module => ListingKind.Module,
        _ => ListingKind.Weapon
    };

    private static IReadOnlyList<MarketItem> Listing(IEnumerable<MarketItem> items)
    {
        var byName = items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var itemVariants = byName.Where(item => item.Base != null).ToLookup(item => item.Base!, StringComparer.OrdinalIgnoreCase);
        var listing = byName.Where(item => item.Base == null).SelectMany(item => itemVariants[item.Item].Prepend(item)).ToList();
        return listing.Concat(byName.Except(listing)).OrderBy(item => item.Kind).ToList();
    }

    // The item variant at its fixed price, or at its base item's price times its factor; null, with the reason in
    // problems, if it isn't traded. Kinds has the kind of every item that can have a price. The product is a decimal, so a
    // factor such as 1.15 doesn't fall short of a rounding step.
    private MarketItem? Offer(ItemVariant itemVariant, IReadOnlyDictionary<string, ContentKind> kinds, List<string> problems)
    {
        var price = itemVariant.Price ?? (Find(itemVariant.Item) is { } baseItem ? Round((double)(baseItem.Price * (decimal)itemVariant.PriceFactor!.Value)) : 0);
        if (price > 0 && kinds.TryGetValue(itemVariant.Item, out var kind))
            return new MarketItem(itemVariant.Key, itemVariant.Name, kind, price, itemVariant.Item, itemVariant.AppearsIn(ItemVariantAvailability.Market),
                Find(itemVariant.Item)?.Type);
        problems.Add($"Item variant '{itemVariant.Id}' isn't traded: its base item isn't traded");
        return null;
    }

    // The variant at its fixed price, or at its chassis's price plus that of each item it carries; null if it
    // isn't priced, with the reason in problems unless its fixed price is 0.
    private MarketVariant? Offer(Variant variant, List<string> problems)
    {
        var parts = variant.Loadout.Items.Prepend(variant.Chassis).Select(Find).ToList();
        var traded = parts.Where(part => part != null).Select(part => part!).ToList();
        if (variant.Price is { } fixedPrice)
        {
            if (fixedPrice == 0)
                return null;
            var resale = Resale(variant);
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

    // No market pays more than this for a unit of variant with its items: the chassis and each traded item at what they
    // sell for on their own in a contested sector.
    private int Resale(Variant variant) =>
        (int)Math.Min(int.MaxValue, variant.Loadout.Items.Prepend(variant.Chassis).Select(Find).Sum(part => part == null ? 0L : SellPrice(part, true)));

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

    // Price times both factors, rounded as Round does. The product is a decimal, as for the price of an item variant.
    private int Scaled(int price, double factor, double other) => Round((double)(price * (decimal)factor * (decimal)other));

    // A price rounded to the rules' step, at least one step; a value of zero stays zero, meaning not traded.
    private int Round(double value) =>
        value <= 0 ? 0 : (int)Math.Min(int.MaxValue, Math.Max(_rules.RoundTo, Math.Round(value / _rules.RoundTo, MidpointRounding.AwayFromZero) * _rules.RoundTo));
}
