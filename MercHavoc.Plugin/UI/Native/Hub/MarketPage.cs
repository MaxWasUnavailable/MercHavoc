using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.ExceptionServices;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native.UnitBay;
using MercHavoc.Plugin.Units;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's market. Views: the outfit's offers (<see cref="Market.OffersShelf" />), the basics, the factions'
///     stocks its standing shows (<see cref="Market.FactionShelves" />, a view only while there is one: a section per
///     faction under its name), its units and its stock (gear and chassis pieces). Entries come in sections by kind, each
///     under a header with its count. Under the view buttons a <see cref="MarketFilterRow" /> searches the view's entries,
///     filters them by kind and the kind's facets (<see cref="MarketFacets" />) and, for sale, by what the funds cover,
///     with the day of the next restock beside the offers and faction stocks. A tile per entry with its price (a sale
///     price in the outfit's stock, a condition for a unit), the count left of an offer, its <see cref="HoverCard" />
///     (<see cref="StatCards" />), and a stamp on one sold out or locked; beside them the selected entry with its prices,
///     counts and standing, its buy or sell button and the game's stats of its item. A variant shows its traits and
///     loadout, a unit its traits, a chassis piece how far the outfit's pieces go to a full set. A unit in work can't be
///     sold, and a buy the funds don't cover is disabled. The latest trade is shown until the tab is left or a day passes.
///     The view and each view's filter are kept while the outfit is played; a selected entry the filter hides is let go.
///     Switching views, selecting and filtering change the page in place; a view's tiles beyond what the page shows are
///     made on the frames after it (<see cref="FrameSlices" />). The item lookup, the market and the copies the first
///     build makes are made as the main game menu loads.
/// </summary>
[Feature(OutfitMarket.FeatureName)]
internal sealed class MarketPage : IHubPage
{
    private const float PaneSpacing = 24f;
    private const float SectionSpacing = 6f;
    private const int FirstRows = 3;
    private const string PieceId = "piece|";

    private static readonly (View View, string Label)[] Views =
        [(View.Offers, "Offers"), (View.Basics, "Basics"), (View.Factions, "Factions"), (View.Units, "Your Units"), (View.Stock, "Your Stock")];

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
        Offers,
        Basics,
        Factions,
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
            _view = View.Offers;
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

        var reputation = OutfitContracts.Book().Reputation;
        var shelves = market.FactionShelves(context.Company, reputation);
        if (_view == View.Factions && shelves.Count == 0)
            _view = View.Offers;
        var restock = context.Company.Market.NextRestock(context.Company.Date) is { } next ? $"Restock Day {next.Day}" : null;

        var row = NativeWidgets.Row(context.Root, PaneSpacing);
        var left = HubRows.Pane(row, 2f, true);
        var buttons = NativeWidgets.Row(left, expandWidth: false);
        var viewButtons = new Dictionary<View, Button>();
        Action<View>? showView = null;
        foreach (var (view, label) in Views.Where(view => view.View != View.Factions || shelves.Count > 0))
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
        ViewPanel shown = null!;
        shown = PanelOf(_view);
        shown.Show(true);
        BuildDetails(details, shown);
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
            var groups = Groups(view, context, market, shelves, reputation);
            panel = new ViewPanel(groups, FilterOf(view));
            var listings = panel.Entries.Select(entry => entry.Listing).ToList();
            panel.Bar = new MarketFilterRow(bars, panel.Filter, listings, MarketFacets.NamesOf, view is not (View.Units or View.Stock),
                view is View.Offers or View.Factions ? restock : null);
            panel.Body = NativeWidgets.Column(list);
            panel.Empty = NativeWidgets.Label(panel.Body, view == View.Stock && panel.Entries.Count == 0 ? "Nothing in stock." : "Nothing here.",
                NativeWidgets.MutedColor);
            foreach (var group in panel.Groups)
            {
                if (group.Title != null)
                {
                    NativeWidgets.Header(panel.Body, group.Title);
                    group.Header = panel.Body.GetChild(panel.Body.childCount - 1).gameObject;
                }
                foreach (var section in group.Sections)
                {
                    section.Column = NativeWidgets.Column(panel.Body, SectionSpacing);
                    if (section.Title != null)
                        section.Count = SectionHeader(section.Column, section.Title);
                    section.Grid = NativeWidgets.TileGrid(section.Column, columns);
                }
            }

            panel.Refilter(context.Company.Funds);
            DropHiddenSelection(panel);
            var slices = FrameSlices.On(panel.Body.gameObject, MercHavocPlugin.Log);
            for (var i = 0; i < panel.Entries.Count; i++)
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
            var tile = NativeWidgets.Tile(panel.SectionOf(index).Grid, _items!.Find(entry.Item), entry.Caption, () => Select(panel, entry.Id))
                .Badge(entry.Badge)
                .Selected(entry.Id == _selected);
            if (entry.Count is { } count)
                tile.Note($"×{count}");
            if (entry.Stamp is { } stamp)
                tile.Stamp(stamp);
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
            BuildDetails(details, shown);
        }

        // The selected tile's entry, or the funds when none is selected or it is gone.
        void BuildDetails(Transform column, ViewPanel panel)
        {
            if (panel.Entries.FirstOrDefault(entry => entry.Id == _selected) is { } selected)
                selected.Details(column);
            else
            {
                NativeWidgets.Header(column, "Market");
                NativeWidgets.PropertyRow(column, "Funds", MercText.Scrip(context.Company.Funds));
            }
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

    // The view's filter, made on first use: units are only searched, everything else also by kind and its facets.
    private MarketFilter FilterOf(View view)
    {
        if (!_filters.TryGetValue(view, out var filter))
            _filters[view] = filter = new MarketFilter(view == View.Units ? 0 : MarketFacets.KindFacets + 1);
        return filter;
    }

    // A section header: the title, its count at the right and a rule under them; returns the count's text.
    private static TMP_Text SectionHeader(Transform parent, string title)
    {
        var line = NativeWidgets.Row(parent);
        NativeWidgets.Label(line, title);
        var count = NativeWidgets.Label(line, "", NativeWidgets.MutedColor);
        count.alignment = TextAlignmentOptions.TopRight;
        var rule = new GameObject("MercHavoc.Rule", typeof(RectTransform), typeof(Image));
        rule.transform.SetParent(parent, false);
        var image = rule.GetComponent<Image>();
        image.color = NativeWidgets.MutedColor;
        image.raycastTarget = false;
        var layout = NativeWidgets.Layout(image);
        layout.minHeight = layout.preferredHeight = 1f;
        return count;
    }

    // The view's entries, in groups of sections by kind.
    private List<Group> Groups(View view, PageContext context, Market market, IReadOnlyList<FactionShelf> shelves, Reputation reputation)
    {
        var company = context.Company;
        return view switch
        {
            View.Offers => [ByKind(null, market.OffersShelf(company).Select(entry => ForSale(context, market, entry, reputation)))],
            View.Basics => [ByKind(null, market.BasicsShelf().Select(entry => ForSale(context, market, entry, reputation)))],
            View.Factions => shelves.Select(shelf => ByKind(shelf.Faction.Name, shelf.Entries.Select(entry => ForSale(context, market, entry, reputation)))).ToList(),
            View.Units => [new Group(null, [new Section(null, company.Units.Select(unit => OwnedUnit(context, market, unit)).ToList())])],
            _ => [ByKind(null, StockEntries(context, market))]
        };
    }

    private static Group ByKind(string? title, IEnumerable<Entry> entries) =>
        new(title, entries.GroupBy(entry => entry.Kind).OrderBy(kinds => kinds.Key)
            .Select(kinds => new Section(MarketFacets.Label(kinds.Key), kinds.OrderBy(entry => entry.Caption, StringComparer.OrdinalIgnoreCase).ToList())).ToList());

    // An entry of a shelf: its price, the count left and a stamp when it can't be bought.
    private Entry ForSale(PageContext context, Market market, ShelfEntry shelf, Reputation reputation)
    {
        var (item, name, card) = Shown(market, shelf.Key);
        var stamp = shelf.State switch
        {
            ShelfState.SoldOut => "Sold out",
            ShelfState.Locked => "Locked",
            _ => null
        };
        return new Entry($"{shelf.List}|{shelf.Key}", item, name, shelf.Kind, Formats.Amount(shelf.Price), stamp == null ? shelf.Count : null, stamp, card,
            Listing(name, item, shelf.Kind, shelf.Price), column => BuildForSale(column, context, market, shelf, reputation, item, name));
    }

    // The item a listing shows, its name and what attaches its hover card.
    private (string Item, string Name, Action<NativeTile> Card) Shown(Market market, string key)
    {
        if (ListingKeys.Piece(key) is { } chassis)
        {
            var piece = new ChassisPiece(chassis);
            var name = PieceName(piece);
            return (chassis, name, tile => StatCards.OfPiece(tile, _items!, OutfitDebrief.Builds(), piece, name));
        }

        if (ListingKeys.Variant(key) is { } id && market.FindVariant(id) is { } offer)
            return (offer.Variant.Chassis, offer.Variant.Name, tile => StatCards.OfVariant(tile, offer.Variant, _items!));
        return (key, market.Find(key)?.Name ?? _items!.Name(key), tile => StatCards.OfItem(tile, _items!, key));
    }

    private static string PieceName(ChassisPiece piece) => $"{OutfitDebrief.Builds().NameOf(piece)} Piece";

    private Entry OwnedUnit(PageContext context, Market market, UnitInstance unit) =>
        new(unit.Id.ToString(CultureInfo.InvariantCulture), unit.Chassis, unit.ToString(), ListingKind.Unit, $"{unit.ConditionPercent}%", null, null,
            tile => StatCards.OfUnit(tile, context.Company, unit, _items!), new FilterListing(unit.ToString(), [], 0),
            column => BuildUnit(column, context, market, unit));

    // The outfit's gear and chassis pieces, each with its sale price.
    private IEnumerable<Entry> StockEntries(PageContext context, Market market)
    {
        var company = context.Company;
        foreach (var gear in company.Stock.Items)
        {
            var traded = market.Find(gear.Item) is { Kind: not ContentKind.Vehicle } found ? found : null;
            var kind = (traded?.Kind ?? (_items!.Find(gear.Item) is { } data ? GameContent.KindOf(data) : null)) == ContentKind.Module ? ListingKind.Module : ListingKind.Weapon;
            var name = _items!.Name(gear.Item);
            yield return new Entry(gear.Item, gear.Item, name, kind, traded == null ? null : Formats.Amount(market.SellPrice(traded)), gear.Count, null,
                tile => StatCards.OfItem(tile, _items!, gear.Item), Listing(name, gear.Item, kind, 0),
                column => BuildStock(column, context, market, gear.Item));
        }

        foreach (var held in company.ChassisPieces.Items)
        {
            var piece = held.Piece;
            var name = PieceName(piece);
            var price = market.PieceSellPrice(piece.Chassis);
            yield return new Entry(PieceId + UnitAssembly.Key(piece), piece.Chassis, name, ListingKind.Piece, price is { } p ? Formats.Amount(p) : null, held.Count, null,
                tile => StatCards.OfPiece(tile, _items!, OutfitDebrief.Builds(), piece, name), Listing(name, piece.Chassis, ListingKind.Piece, 0),
                column => BuildStockPiece(column, context, piece, name, price));
        }
    }

    // What the filter tests of an entry: the facets of its item and its kind.
    private FilterListing Listing(string name, string item, ListingKind kind, int price)
    {
        var values = _facets!.Of(_items!.Find(item)).ToList();
        while (values.Count < MarketFacets.KindFacets)
            values.Add(null);
        values.Add(new FacetValue(MarketFacets.Label(kind), (int)kind));
        return new FilterListing(name, values, price);
    }

    private void BuildForSale(Transform column, PageContext context, Market market, ShelfEntry shelf, Reputation reputation, string item, string name)
    {
        var company = context.Company;
        var variant = ListingKeys.Variant(shelf.Key) is { } id ? market.FindVariant(id)?.Variant : null;
        var piece = ListingKeys.Piece(shelf.Key) is { } chassis ? new ChassisPiece(chassis) : null;
        NativeWidgets.Header(column, name);
        if (variant != null)
            NativeWidgets.PropertyRow(column, "Chassis", _items!.Name(variant.Chassis));
        NativeWidgets.PropertyRow(column, "Price", MercText.Scrip(shelf.Price) + (shelf.DiscountPercent > 0 ? $" (-{shelf.DiscountPercent}%)" : ""));
        if (shelf.Count is { } left)
            NativeWidgets.PropertyRow(column, "In Offer", left.ToString(CultureInfo.InvariantCulture));
        if (shelf is { State: ShelfState.Locked, FactionId: { } factionId })
        {
            var rules = reputation.Rules.Standing;
            NativeWidgets.PropertyRow(column, "Requires", rules.BandAt(rules.MarketAccess).Name, NativeWidgets.SelectedColor);
            var standing = FactionStanding.With(reputation, factionId);
            var text = $"{standing.Band}, {MercText.Signed(standing.Standing)}";
            if (HubRows.ToneColor(standing.Tone) is { } tone)
                NativeWidgets.PropertyRow(column, "Standing", text, tone);
            else
                NativeWidgets.PropertyRow(column, "Standing", text);
        }

        if (piece != null)
        {
            var held = company.ChassisPieces.Count(piece);
            NativeWidgets.PropertyRow(column, "In Stock", held.ToString(CultureInfo.InvariantCulture));
            if (UnitAssembly.Needed(piece) is { } needed)
                NativeWidgets.PropertyRow(column, "Full Set", $"{held} / {needed}");
        }
        else if (shelf.Kind == ListingKind.Unit)
            NativeWidgets.PropertyRow(column, "Owned", company.Units.Count(unit => variant != null
                ? string.Equals(unit.Variant, variant.Id, StringComparison.OrdinalIgnoreCase)
                : string.Equals(unit.Chassis, item, StringComparison.OrdinalIgnoreCase)).ToString(CultureInfo.InvariantCulture));
        else
            NativeWidgets.PropertyRow(column, "In Stock", company.Stock.Count(item).ToString(CultureInfo.InvariantCulture));

        NativeWidgets.PropertyRow(column, "Funds", MercText.Scrip(company.Funds));
        if (shelf.State == ShelfState.ForSale)
            NativeWidgets.Button(column, $"Buy for {MercText.Scrip(shelf.Price)}", () => Trade(context, () => Buy(shelf, item)), company.Funds >= shelf.Price);
        else
            NativeWidgets.Button(column, shelf.State == ShelfState.Locked ? "Locked" : "Sold out", () => { }, false);

        if (variant != null)
        {
            UnitDetail.Traits(column, variant.Changes.Traits);
            UnitDetail.Loadout(column, variant.Loadout, variant.Chassis, variant.Changes, _items!);
        }
        else if (shelf.Kind == ListingKind.Unit)
            NativeWidgets.Label(column, "No loadout", NativeWidgets.MutedColor);

        Properties(column, item);
    }

    // Buys one of the shelf entry, from its faction's stock if it is in one; returns what the trade did.
    private static string Buy(ShelfEntry shelf, string item)
    {
        var faction = shelf.FactionId;
        if (ListingKeys.Piece(shelf.Key) is { } chassis)
            return OutfitMarket.BuyPieces(chassis, 1, faction).Description;
        if (ListingKeys.Variant(shelf.Key) is { } id)
            return $"Bought unit {OutfitMarket.BuyVariant(id, faction)}";
        return shelf.Kind == ListingKind.Unit ? $"Bought unit {OutfitMarket.BuyUnit(item, faction)}" : OutfitMarket.Buy(item, 1, faction).Description;
    }

    private void BuildUnit(Transform column, PageContext context, Market market, UnitInstance unit)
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
        if (traded == null || traded.Kind == ContentKind.Vehicle)
            NativeWidgets.PropertyRow(column, "Sells For", "Not traded");
        else
            NativeWidgets.PropertyRow(column, "Sells For", MercText.Scrip(market.SellPrice(traded)));
        NativeWidgets.PropertyRow(column, "In Stock", context.Company.Stock.Count(item).ToString(CultureInfo.InvariantCulture));
        NativeWidgets.PropertyRow(column, "Funds", MercText.Scrip(context.Company.Funds));
        if (traded is { Kind: not ContentKind.Vehicle })
        {
            var price = market.SellPrice(traded);
            NativeWidgets.Button(column, $"Sell for {MercText.Scrip(price)}", () => Trade(context, () => OutfitMarket.Sell(item, 1).Description));
        }

        Properties(column, item);
    }

    private void BuildStockPiece(Transform column, PageContext context, ChassisPiece piece, string name, int? price)
    {
        var company = context.Company;
        var held = company.ChassisPieces.Count(piece);
        NativeWidgets.Header(column, name);
        NativeWidgets.PropertyRow(column, "Sells For", price is { } p ? MercText.Scrip(p) : "Not traded");
        NativeWidgets.PropertyRow(column, "In Stock", held.ToString(CultureInfo.InvariantCulture));
        if (UnitAssembly.Needed(piece) is { } needed)
            NativeWidgets.PropertyRow(column, "Full Set", $"{held} / {needed}");
        NativeWidgets.PropertyRow(column, "Funds", MercText.Scrip(company.Funds));
        if (price is { } sellPrice)
            NativeWidgets.Button(column, $"Sell for {MercText.Scrip(sellPrice)}", () => Trade(context, () => OutfitMarket.SellPieces(piece, 1).Description));
        Properties(column, piece.Chassis);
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

    // A view's part of the page: its filter row, and in its body its line for an empty list and its groups of sections,
    // with the entries and the tiles made so far.
    private sealed class ViewPanel
    {
        private readonly List<FilterListing> _listings;
        private readonly Section[] _sectionOf;
        private HashSet<Entry> _shown = [];

        public ViewPanel(List<Group> groups, MarketFilter filter)
        {
            Groups = groups;
            Filter = filter;
            var sections = groups.SelectMany(group => group.Sections).ToList();
            Entries = sections.SelectMany(section => section.Entries).ToList();
            _sectionOf = sections.SelectMany(section => section.Entries.Select(_ => section)).ToArray();
            _listings = Entries.Select(entry => entry.Listing).ToList();
            Tiles = new NativeTile?[Entries.Count];
        }

        public List<Group> Groups { get; }

        public List<Entry> Entries { get; }

        public MarketFilter Filter { get; }

        public NativeTile?[] Tiles { get; }

        public MarketFilterRow Bar { get; set; } = null!;

        public RectTransform Body { get; set; } = null!;

        public TMP_Text Empty { get; set; } = null!;

        public Section SectionOf(int index) => _sectionOf[index];

        public bool IsShown(Entry entry) => _shown.Contains(entry);

        public bool Shows(string id) => _shown.Any(entry => entry.Id == id);

        public void Refilter(int funds) => _shown = [.. Filter.Apply(Entries, entry => entry.Listing, funds)];

        public void Show(bool shown)
        {
            Bar.Root.SetActive(shown);
            Body.gameObject.SetActive(shown);
        }

        // Shows the tiles the filter leaves, and the sections and groups that have any. A grid is as tall as its shown
        // tiles, made or not, so the list keeps its height while the rest are made.
        public void ShowTiles()
        {
            for (var i = 0; i < Tiles.Length; i++)
                if (Tiles[i] is { } tile)
                    tile.GameObject.SetActive(_shown.Contains(Entries[i]));
            foreach (var group in Groups)
            {
                var groupShown = false;
                foreach (var section in group.Sections)
                {
                    var count = section.Entries.Count(_shown.Contains);
                    section.Column.gameObject.SetActive(count > 0);
                    groupShown |= count > 0;
                    if (section.Count != null)
                        section.Count.text = count.ToString(CultureInfo.InvariantCulture);
                    var grid = section.Grid.GetComponent<GridLayoutGroup>();
                    var rows = (count + grid.constraintCount - 1) / grid.constraintCount;
                    NativeWidgets.Layout(section.Grid).minHeight = rows == 0 ? 0f : rows * (grid.cellSize.y + grid.spacing.y) - grid.spacing.y + grid.padding.vertical;
                }

                if (group.Header != null)
                    group.Header.SetActive(groupShown);
            }

            Empty.gameObject.SetActive(_shown.Count == 0);
            Bar.Count(_shown.Count, Entries.Count, Filter.IsActive(_listings));
        }

        public void Select(string? id, bool selected)
        {
            for (var i = 0; i < Entries.Count; i++)
                if (Entries[i].Id == id && Tiles[i] is { } tile)
                    tile.Selected(selected);
        }
    }

    // A faction's sections under its name, or a view's sections without one.
    private sealed class Group(string? title, List<Section> sections)
    {
        public string? Title { get; } = title;
        public List<Section> Sections { get; } = sections;
        public GameObject? Header { get; set; }
    }

    // The entries of one kind under a header with their count, or a view's entries without one.
    private sealed class Section(string? title, List<Entry> entries)
    {
        public string? Title { get; } = title;
        public List<Entry> Entries { get; } = entries;
        public RectTransform Column { get; set; } = null!;
        public TMP_Text? Count { get; set; }
        public RectTransform Grid { get; set; } = null!;
    }

    // A tile of the list: the id the selection holds, the item shown, its caption, kind, badge, count left and stamp,
    // what attaches its hover card, what the filter tests and what shows it selected.
    private sealed class Entry(
        string id,
        string item,
        string caption,
        ListingKind kind,
        string? badge,
        int? count,
        string? stamp,
        Action<NativeTile> card,
        FilterListing listing,
        Action<Transform> details)
    {
        public string Id { get; } = id;
        public string Item { get; } = item;
        public string Caption { get; } = caption;
        public ListingKind Kind { get; } = kind;
        public string? Badge { get; } = badge;
        public int? Count { get; } = count;
        public string? Stamp { get; } = stamp;
        public Action<NativeTile> Card { get; } = card;
        public FilterListing Listing { get; } = listing;
        public Action<Transform> Details { get; } = details;
    }
}
