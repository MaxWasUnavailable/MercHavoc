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
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's market: filter buttons for what the outfit's stock sells (<see cref="Market.Sells" />) by kind (chassis, weapons, modules) and for the
///     outfit's units and stock; under them a <see cref="MarketFilterRow" /> that searches the kind's entries and, for a
///     kind for sale, filters them by its facets (<see cref="MarketFacets" />) and what the funds cover; a tile per entry
///     with its price, condition or count and its <see cref="HoverCard" /> (<see cref="StatCards" />); and beside them the
///     selected entry with its prices, its buy or sell button and the game's stats of the item. Each chassis is followed by its variants, and each weapon and module by its item variants,
///     in the order <see cref="Market.Items" /> lists them; a variant shows its traits and loadout, and a unit its traits. Buying a chassis adds a bare unit and buying a variant a unit with the
///     variant's loadout fitted; selling a unit returns its fitted items to stock. A unit in work can't be sold, and a buy
///     the funds don't cover is disabled. The latest trade is shown until the tab is left or a day passes. The view and
///     each kind's filter are kept while the outfit is played; a selected entry the filter hides is let go. Switching views,
///     selecting and filtering change the page in place; a view's tiles beyond what the page shows are made on the frames
///     after it (&lt;see cref="FrameSlices" /&gt;). The item lookup, the market and the copies the first build makes are made as
///     the main game menu loads.
/// </summary>
[Feature(OutfitMarket.FeatureName)]
internal sealed class MarketPage : IHubPage
{
    private const float PaneSpacing = 24f;
    private const string VariantPrefix = "variant:";
    private const int FirstRows = 3;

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

    public MarketPage() => MenuTabs.Installed += Prepare;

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
            LoadItems();
        }

        var market = OutfitMarket.Stocked(out var unavailable);
        if (market == null)
        {
            NativeWidgets.Label(NativeWidgets.Column(context.Root), unavailable, NativeWidgets.RefusalColor);
            return;
        }

        if (_lastTradeDate != context.Company.Date)
            _lastTrade = null;

        var row = NativeWidgets.Row(context.Root, PaneSpacing);
        var left = HubRows.Pane(row, 2f, true);
        var buttons = NativeWidgets.Row(left, expandWidth: false);
        var viewButtons = new Dictionary<View, Button>();
        Action<View>? showView = null;
        foreach (var (view, label) in Views)
        {
            var button = NativeWidgets.FilterButton(buttons, label, () => showView?.Invoke(view), view == _view);
            NativeWidgets.Layout(button).preferredWidth = SubTabBar.ButtonWidth;
            viewButtons[view] = button;
        }

        var bars = NativeWidgets.Column(left);
        NativeWidgets.Layout(bars).flexibleHeight = 0f;
        if (_lastTrade != null)
            NativeWidgets.Label(left, _lastTrade, NativeWidgets.MutedColor);
        var list = NativeWidgets.ScrollList(left);
        var details = HubRows.Pane(row, 1f);
        var columns = HubRows.TileColumns(context.Root, 2f / 3f, PaneSpacing);
        // The first rows of tiles are made with the page; the rest follow a few at a time on later frames.
        var firstTiles = columns * FirstRows;
        var panels = new Dictionary<View, ViewPanel>();
        var shown = PanelOf(_view);
        shown.Show(true);
        BuildDetails(details, context, market);
        showView = Show;

        // Switches the view in place; a view's panel is made the first time it is shown and kept until the page is rebuilt.
        void Show(View view)
        {
            if (view == _view)
                return;
            shown.Show(false);
            NativeWidgets.Mark(viewButtons[_view], false);
            _view = view;
            _selected = null;
            shown = PanelOf(view);
            NativeWidgets.Mark(viewButtons[view], true);
            shown.Show(true);
            list.anchoredPosition = Vector2.zero;
            RebuildDetails();
        }

        ViewPanel PanelOf(View view)
        {
            if (panels.TryGetValue(view, out var panel))
                return panel;
            var entries = Entries(view, context.Company, market);
            panel = new ViewPanel(entries, FilterOf(view));
            var listings = entries.Select(entry => entry.Listing).ToList();
            panel.Bar = new MarketFilterRow(bars, panel.Filter, listings, FacetsOf(view), view is not (View.Units or View.Stock));
            panel.Empty = NativeWidgets.Label(list, view == View.Stock && entries.Count == 0 ? "Nothing in stock." : "Nothing here.", NativeWidgets.MutedColor);
            panel.Grid = NativeWidgets.TileGrid(list, columns);
            panel.Refilter(context.Company.Funds);
            DropHiddenSelection(panel);
            var slices = FrameSlices.On(panel.Grid.gameObject, MercHavocPlugin.Log);
            for (var i = 0; i < entries.Count; i++)
            {
                var index = i;
                if (i < firstTiles)
                    MakeTile(panel, index);
                else
                    slices.Add(() => MakeTile(panel, index));
            }

            panel.ShowTiles();
            // Filters the tiles in place, so the filter's controls keep their focus.
            panel.Bar.Changed += () =>
            {
                try
                {
                    var selected = _selected;
                    panel.Refilter(context.Company.Funds);
                    DropHiddenSelection(panel);
                    if (_selected != selected)
                    {
                        panel.Select(selected, false);
                        RebuildDetails();
                    }

                    panel.ShowTiles();
                    list.anchoredPosition = Vector2.zero;
                }
                catch (Exception e)
                {
                    // Shown as a failed action, which rebuilds the page.
                    context.Run(() => ExceptionDispatchInfo.Capture(e).Throw());
                }
            };
            panels[view] = panel;
            return panel;
        }

        void MakeTile(ViewPanel panel, int index)
        {
            var entry = panel.Entries[index];
            var tile = NativeWidgets.Tile(panel.Grid, _items!.Find(entry.Item), entry.Caption, () => Select(panel, entry.Id))
                .Badge(entry.Badge)
                .Selected(entry.Id == _selected);
            entry.Card(tile);
            tile.GameObject.SetActive(panel.IsShown(entry));
            panel.Tiles[index] = tile;
        }

        // Selects a tile in place: only the two tiles and the details change.
        void Select(ViewPanel panel, string id)
        {
            if (id == _selected)
                return;
            panel.Select(_selected, false);
            _selected = id;
            panel.Select(id, true);
            RebuildDetails();
        }

        void DropHiddenSelection(ViewPanel panel)
        {
            if (_selected != null && !panel.Shows(_selected))
                _selected = null;
        }

        void RebuildDetails()
        {
            for (var i = details.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(details.GetChild(i).gameObject);
            BuildDetails(details, context, market);
        }
    }

    // Makes what the first build needs as the main game menu loads: the item lookup and its facets, the market and the
    // copies the tiles and stat rows are made from.
    private void Prepare()
    {
        LoadItems();
        OutfitMarket.Current(out _);
        NativeWidgets.Prepare();
    }

    private void LoadItems()
    {
        var items = GameItems.Load();
        if (items != _items)
            _facets = new MarketFacets();
        _items = items;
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
    private List<Entry> Entries(View view, Company company, Market market) => view switch
    {
        View.Units => company.Units.Select(u => new Entry(u.Id.ToString(CultureInfo.InvariantCulture), u.Chassis, u.ToString(), $"{u.ConditionPercent}%",
            tile => StatCards.OfUnit(tile, company, u, _items!), Listing(u.ToString(), u.Chassis))).ToList(),
        View.Stock => company.Stock.Items.Select(g => new Entry(g.Item, g.Item, _items!.Name(g.Item), $"x{g.Count}",
            tile => StatCards.OfItem(tile, _items!, g.Item), Listing(_items!.Name(g.Item), g.Item))).ToList(),
        View.Chassis => ChassisEntries(company, market),
        _ => market.Items.Where(i => i.Kind == KindOf(view) && market.Sells(company, i.Item)).Select(ForSale).ToList()
    };

    // Each chassis the stock sells followed by the variants of it the stock sells; variants of a chassis that isn't
    // traded bare come last.
    private List<Entry> ChassisEntries(Company company, Market market)
    {
        var sold = market.Variants.Where(offer => market.Sells(company, ListingKeys.OfVariant(offer.Variant.Id))).ToList();
        var variants = sold.ToLookup(offer => offer.Variant.Chassis, StringComparer.OrdinalIgnoreCase);
        var entries = new List<Entry>();
        foreach (var chassis in market.Items.Where(i => i.Kind == ContentKind.Vehicle))
        {
            if (market.Sells(company, chassis.Item))
                entries.Add(ForSale(chassis));
            entries.AddRange(variants[chassis.Item].Select(ForSale));
        }

        entries.AddRange(sold.Where(offer => market.Find(offer.Variant.Chassis) is not { Kind: ContentKind.Vehicle }).Select(ForSale));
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

    // A view's part of the page: its filter row, its line for an empty list and its tile grid, with the entries and the
    // tiles made so far.
    private sealed class ViewPanel(List<Entry> entries, MarketFilter filter)
    {
        private readonly List<FilterListing> _listings = entries.Select(entry => entry.Listing).ToList();
        private HashSet<Entry> _shown = [];

        public List<Entry> Entries { get; } = entries;

        public MarketFilter Filter { get; } = filter;

        public NativeTile?[] Tiles { get; } = new NativeTile?[entries.Count];

        public MarketFilterRow Bar { get; set; } = null!;

        public TMP_Text Empty { get; set; } = null!;

        public RectTransform Grid { get; set; } = null!;

        public bool IsShown(Entry entry) => _shown.Contains(entry);

        public bool Shows(string id) => _shown.Any(entry => entry.Id == id);

        public void Refilter(int funds) => _shown = [.. Filter.Apply(Entries, entry => entry.Listing, funds)];

        public void Show(bool shown)
        {
            Bar.Root.SetActive(shown);
            Grid.gameObject.SetActive(shown);
            Empty.gameObject.SetActive(shown && _shown.Count == 0);
        }

        // Shows the tiles the filter leaves. The grid is as tall as all of them, made or not, so the list keeps its
        // height while the rest are made.
        public void ShowTiles()
        {
            for (var i = 0; i < Tiles.Length; i++)
                if (Tiles[i] is { } tile)
                    tile.GameObject.SetActive(_shown.Contains(Entries[i]));
            Empty.gameObject.SetActive(Grid.gameObject.activeSelf && _shown.Count == 0);
            var grid = Grid.GetComponent<GridLayoutGroup>();
            var rows = (_shown.Count + grid.constraintCount - 1) / grid.constraintCount;
            NativeWidgets.Layout(Grid).minHeight = rows == 0 ? 0f : rows * (grid.cellSize.y + grid.spacing.y) - grid.spacing.y + grid.padding.vertical;
            Bar.Count(_shown.Count, Entries.Count, Filter.IsActive(_listings));
        }

        public void Select(string? id, bool selected)
        {
            for (var i = 0; i < Entries.Count; i++)
                if (Entries[i].Id == id && Tiles[i] is { } tile)
                    tile.Selected(selected);
        }
    }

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
