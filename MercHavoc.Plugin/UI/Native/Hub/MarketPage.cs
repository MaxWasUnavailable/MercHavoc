using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.ExceptionServices;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Text;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native.UnitBay;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's market: filter buttons for the items for sale by kind (chassis, weapons, modules) and for the
///     outfit's units and stock; under them a <see cref="MarketFilterRow" /> that searches the kind's entries and, for a
///     kind for sale, filters them by its facets (<see cref="MarketFacets" />) and what the funds cover; a tile per entry
///     with its price, condition or count and its <see cref="HoverCard" /> (<see cref="StatCards" />); and beside them the
///     selected entry with its prices, its buy or sell button and the game's stats of the item. Each chassis is followed by its variants, and each weapon and module by its item variants,
///     in the order <see cref="Market.Items" /> lists them; a variant shows its traits and loadout, and a unit its traits. Buying a chassis adds a bare unit and buying a variant a unit with the
///     variant's loadout fitted; selling a unit returns its fitted items to stock. A unit in work can't be sold, and a buy
///     the funds don't cover is disabled. The latest trade is shown until the tab is left or a day passes. The view and
///     each kind's filter are kept while the outfit is played; a selected entry the filter hides is let go.
/// </summary>
[Feature(OutfitMarket.FeatureName)]
internal sealed class MarketPage : IHubPage
{
    private const float PaneSpacing = 24f;
    private const string VariantPrefix = "variant:";

    private static readonly (View View, string Label)[] Views =
        [(View.Chassis, "Chassis"), (View.Equipment, "Weapons"), (View.Modules, "Modules"), (View.Units, "Your Units"), (View.Stock, "Your Stock")];

    private readonly Dictionary<View, MarketFilter> _filters = new();

    private Company? _outfit;
    private View _view;
    private string? _selected;
    private string? _lastTrade;
    private CalendarDate _lastTradeDate;
    private GameItems? _items;
    private MarketFacets? _facets;

    private enum View
    {
        Chassis,
        Equipment,
        Modules,
        Units,
        Stock
    }

    public string Title => "Market";

    public int Order => 30;

    public void Build(PageContext context)
    {
        if (!ReferenceEquals(_outfit, context.Company))
        {
            // Another outfit is played: its market starts unfiltered.
            _outfit = context.Company;
            _view = View.Chassis;
            _filters.Clear();
        }

        if (context.Entered || _items == null)
        {
            _selected = null;
            _lastTrade = null;
            var items = GameItems.Load();
            if (items != _items)
                _facets = new MarketFacets();
            _items = items;
        }

        var market = OutfitMarket.Current(out var unavailable);
        if (market == null)
        {
            NativeWidgets.Label(NativeWidgets.Column(context.Root), unavailable, NativeWidgets.RefusalColor);
            return;
        }

        if (_lastTradeDate != context.Company.Date)
            _lastTrade = null;

        var row = NativeWidgets.Row(context.Root, PaneSpacing);
        var left = HubRows.Pane(row, 2f, true);
        var filters = NativeWidgets.Row(left, expandWidth: false);
        foreach (var (view, label) in Views)
            NativeWidgets.Layout(NativeWidgets.FilterButton(filters, label, () => context.Run(() => Show(context, view)), view == _view)).preferredWidth = SubTabBar.ButtonWidth;

        var entries = Entries(context.Company, market);
        var listings = entries.Select(entry => entry.Listing).ToList();
        var filter = FilterOf(_view);
        var forSale = _view is not (View.Units or View.Stock);
        var shown = Shown();
        DropHiddenSelection();

        var bar = new MarketFilterRow(left, filter, listings, FacetsOf(_view), forSale);
        if (_lastTrade != null)
            NativeWidgets.Label(left, _lastTrade, NativeWidgets.MutedColor);
        var list = NativeWidgets.ScrollList(left);
        var empty = NativeWidgets.Label(list, _view == View.Stock && entries.Count == 0 ? "Nothing in stock." : "Nothing here.", NativeWidgets.MutedColor);
        var grid = NativeWidgets.TileGrid(list, HubRows.TileColumns(context.Root, 2f / 3f, PaneSpacing));
        var tiles = entries.Select(entry => Tile(grid, context, entry)).ToList();
        var details = HubRows.Pane(row, 1f);
        ShowTiles();
        BuildDetails(details, context, market);

        // Filters the tiles in place, so the filter's controls keep their focus.
        bar.Changed += () =>
        {
            try
            {
                Refresh();
            }
            catch (Exception e)
            {
                // Shown as a failed action, which rebuilds the page.
                context.Run(() => ExceptionDispatchInfo.Capture(e).Throw());
            }
        };

        void Refresh()
        {
            shown = Shown();
            var selected = _selected;
            DropHiddenSelection();
            if (_selected != selected)
            {
                foreach (var tile in tiles)
                    tile.Selected(false);
                for (var i = details.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(details.GetChild(i).gameObject);
                BuildDetails(details, context, market);
            }

            ShowTiles();
            list.anchoredPosition = Vector2.zero;
        }

        HashSet<Entry> Shown() => [.. filter.Apply(entries, entry => entry.Listing, context.Company.Funds)];

        void DropHiddenSelection()
        {
            if (_selected != null && shown.All(entry => entry.Id != _selected))
                _selected = null;
        }

        void ShowTiles()
        {
            for (var i = 0; i < entries.Count; i++)
                tiles[i].GameObject.SetActive(shown.Contains(entries[i]));
            empty.gameObject.SetActive(shown.Count == 0);
            bar.Count(shown.Count, entries.Count, filter.IsActive(listings));
        }
    }

    private void Show(PageContext context, View view)
    {
        if (view == _view)
            return;
        _view = view;
        _selected = null;
        context.ScrollToTop();
    }

    private NativeTile Tile(Transform grid, PageContext context, Entry entry)
    {
        var tile = NativeWidgets.Tile(grid, _items!.Find(entry.Item), entry.Caption, () => context.Run(() => _selected = entry.Id))
            .Badge(entry.Badge)
            .Selected(entry.Id == _selected);
        entry.Card(tile);
        return tile;
    }

    // The view's filter, made on first use.
    private MarketFilter FilterOf(View view)
    {
        if (!_filters.TryGetValue(view, out var filter))
            _filters[view] = filter = new MarketFilter(FacetsOf(view).Count);
        return filter;
    }

    // The outfit's units and stock are only searched.
    private static IReadOnlyList<string> FacetsOf(View view) => view is View.Units or View.Stock ? [] : MarketFacets.Names(KindOf(view));

    // The view's tiles.
    private List<Entry> Entries(Company company, Market market) => _view switch
    {
        View.Units => company.Units.Select(u => new Entry(u.Id.ToString(CultureInfo.InvariantCulture), u.Chassis, u.ToString(), $"{u.ConditionPercent}%",
            tile => StatCards.OfUnit(tile, company, u, _items!), Listing(u.ToString(), u.Chassis))).ToList(),
        View.Stock => company.Stock.Items.Select(g => new Entry(g.Item, g.Item, _items!.Name(g.Item), $"x{g.Count}",
            tile => StatCards.OfItem(tile, _items!, g.Item), Listing(_items!.Name(g.Item), g.Item))).ToList(),
        View.Chassis => ChassisEntries(market),
        _ => market.Items.Where(i => i.Kind == KindOf(_view)).Select(ForSale).ToList()
    };

    // Each chassis for sale followed by its variants; variants of a chassis that isn't sold bare come last.
    private List<Entry> ChassisEntries(Market market)
    {
        var variants = market.Variants.ToLookup(offer => offer.Variant.Chassis, StringComparer.OrdinalIgnoreCase);
        var entries = new List<Entry>();
        foreach (var chassis in market.Items.Where(i => i.Kind == ContentKind.Vehicle))
        {
            entries.Add(ForSale(chassis));
            entries.AddRange(variants[chassis.Item].Select(ForSale));
        }

        entries.AddRange(market.Variants.Where(offer => market.Find(offer.Variant.Chassis) is not { Kind: ContentKind.Vehicle }).Select(ForSale));
        return entries;
    }

    private Entry ForSale(MarketItem item) =>
        new(item.Item, item.Item, item.Name, Formats.Amount(item.Price), tile => StatCards.OfItem(tile, _items!, item.Item),
            Listing(item.Name, item.Item, item.Price));

    // A variant has the facets of its chassis.
    private Entry ForSale(MarketVariant offer) =>
        new(VariantPrefix + offer.Variant.Id, offer.Variant.Chassis, offer.Variant.Name, Formats.Amount(offer.Price),
            tile => StatCards.OfVariant(tile, offer.Variant, _items!), Listing(offer.Variant.Name, offer.Variant.Chassis, offer.Price));

    // What the filter tests of an entry, with the facets of its item.
    private FilterListing Listing(string name, string item, int price = 0) => new(name, _facets!.Of(_items!.Find(item)), price);

    // The selected tile's entry, or the funds when none is selected or it is gone.
    private void BuildDetails(Transform column, PageContext context, Market market)
    {
        var company = context.Company;
        switch (_view)
        {
            case View.Units when int.TryParse(_selected, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) &&
                                 company.Units.FirstOrDefault(u => u.Id == id) is { } unit:
                BuildUnit(column, context, market, unit);
                break;
            case View.Stock when _selected != null && company.Stock.Count(_selected) > 0:
                BuildStock(column, context, market, _selected);
                break;
            case View.Chassis when _selected != null && _selected.StartsWith(VariantPrefix, StringComparison.Ordinal) &&
                                   market.FindVariant(_selected.Substring(VariantPrefix.Length)) is { } offer:
                BuildVariant(column, context, offer);
                break;
            case View.Chassis or View.Equipment or View.Modules when _selected != null && market.Find(_selected) is { } item:
                BuildForSale(column, context, item);
                break;
            default:
                NativeWidgets.Header(column, "Market");
                NativeWidgets.PropertyRow(column, "Funds", MercText.Scrip(company.Funds));
                break;
        }
    }

    private void BuildForSale(Transform column, PageContext context, MarketItem item)
    {
        var company = context.Company;
        var unit = item.Kind == ContentKind.Vehicle;
        NativeWidgets.Header(column, item.Name);
        NativeWidgets.PropertyRow(column, "Price", MercText.Scrip(item.Price));
        NativeWidgets.PropertyRow(column, unit ? "Owned" : "In Stock",
            (unit ? company.Units.Count(u => string.Equals(u.Chassis, item.Item, StringComparison.OrdinalIgnoreCase)) : company.Stock.Count(item.Item)).ToString());
        NativeWidgets.PropertyRow(column, "Funds", MercText.Scrip(company.Funds));
        var affordable = company.Funds >= item.Price;
        Action buy = unit
            ? () => Trade(context, () => $"Bought unit {OutfitMarket.BuyUnit(item.Item)}")
            : () => Trade(context, () => OutfitMarket.Buy(item.Item, 1).Description);
        NativeWidgets.Button(column, $"Buy for {MercText.Scrip(item.Price)}", buy, affordable);
        if (unit)
            NativeWidgets.Label(column, "No loadout", NativeWidgets.MutedColor);
        Properties(column, item.Item);
    }

    private void BuildVariant(Transform column, PageContext context, MarketVariant offer)
    {
        var company = context.Company;
        var variant = offer.Variant;
        NativeWidgets.Header(column, variant.Name);
        NativeWidgets.PropertyRow(column, "Chassis", _items!.Name(variant.Chassis));
        NativeWidgets.PropertyRow(column, "Price", MercText.Scrip(offer.Price));
        NativeWidgets.PropertyRow(column, "Owned", company.Units.Count(u => string.Equals(u.Variant, variant.Id, StringComparison.OrdinalIgnoreCase)).ToString());
        NativeWidgets.PropertyRow(column, "Funds", MercText.Scrip(company.Funds));
        var affordable = company.Funds >= offer.Price;
        NativeWidgets.Button(column, $"Buy for {MercText.Scrip(offer.Price)}", () => Trade(context, () => $"Bought unit {OutfitMarket.BuyVariant(variant.Id)}"),
            affordable);
        UnitDetail.Traits(column, variant.Changes.Traits);
        UnitDetail.Loadout(column, variant.Loadout, variant.Chassis, variant.Changes, _items!);
        Properties(column, variant.Chassis);
    }

    private void BuildUnit(Transform column, PageContext context, Market market, Core.Units.UnitInstance unit)
    {
        var company = context.Company;
        var price = market.SellPrice(unit);
        NativeWidgets.Header(column, unit.ToString());
        NativeWidgets.PropertyRow(column, "Chassis", _items!.Name(unit.Chassis));
        NativeWidgets.PropertyRow(column, "Condition", $"{unit.ConditionPercent}%");
        NativeWidgets.PropertyRow(column, "Fitted Items", unit.Loadout.Items.Count().ToString());
        NativeWidgets.PropertyRow(column, "Sells For", price is { } p ? MercText.Scrip(p) : "Not traded");
        var reason = company.StateOf(unit) is { Readiness: UnitReadiness.InWork } state ? MercText.State(state) : null;
        if (price is { } sellPrice)
            NativeWidgets.Button(column, $"Sell for {MercText.Scrip(sellPrice)}", () => Trade(context, () => OutfitMarket.SellUnit(unit.Id).Description), reason == null);
        if (reason != null)
            NativeWidgets.Label(column, reason, NativeWidgets.MutedColor);
        UnitDetail.Traits(column, unit.Changes.Traits);
        Properties(column, unit.Chassis);
    }

    private void BuildStock(Transform column, PageContext context, Market market, string item)
    {
        var traded = market.Find(item);
        NativeWidgets.Header(column, _items!.Name(item));
        NativeWidgets.PropertyRow(column, "In Stock", context.Company.Stock.Count(item).ToString());
        if (traded == null || traded.Kind == ContentKind.Vehicle)
            NativeWidgets.PropertyRow(column, "Sells For", "Not traded");
        else
        {
            var price = market.SellPrice(traded);
            NativeWidgets.PropertyRow(column, "Sells For", MercText.Scrip(price));
            NativeWidgets.Button(column, $"Sell for {MercText.Scrip(price)}", () => Trade(context, () => OutfitMarket.Sell(item, 1).Description));
        }

        Properties(column, item);
    }

    private void Properties(Transform column, string item)
    {
        if (_items!.Find(item) is not { } data)
            return;
        NativeWidgets.Spacer(column, 8f);
        NativeWidgets.ItemProperties(column, data);
    }

    // Runs the trade and shows what it did until the tab is left or a day passes.
    private void Trade(PageContext context, Func<string> trade) =>
        context.Run(() =>
        {
            _lastTrade = trade();
            _lastTradeDate = context.Company.Date;
        });

    private static ContentKind KindOf(View view) => view switch
    {
        View.Chassis => ContentKind.Vehicle,
        View.Equipment => ContentKind.Equipment,
        _ => ContentKind.Module
    };

    // A tile of the list: the id the selection holds, the item shown, its caption and badge, what attaches its hover
    // card, and what the filter tests.
    private sealed class Entry(string id, string item, string caption, string badge, Action<NativeTile> card, FilterListing listing)
    {
        public string Id { get; } = id;
        public string Item { get; } = item;
        public string Caption { get; } = caption;
        public string Badge { get; } = badge;
        public Action<NativeTile> Card { get; } = card;
        public FilterListing Listing { get; } = listing;
    }
}
