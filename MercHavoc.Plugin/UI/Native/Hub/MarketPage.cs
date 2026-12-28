using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using MercHavoc.Plugin.Worlds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's market. Views: the outfit's offers (<see cref="Market.OffersShelf" />), the basics, the factions'
///     stocks its standing shows (<see cref="Market.FactionShelves" />, a view only while there is one: a section per
///     faction under its name, with the sectors it is sold in if this isn't one), its units and its stock (gear and chassis pieces). Entries come in sections by kind, each
///     under a header with its count. Under the view tabs (<see cref="TextTab" />) a <see cref="MarketFilterRow" /> searches the view's entries,
///     filters them by kind and the kind's facets (<see cref="MarketFacets" />) and, for sale, by what the funds cover.
///     A tile per entry with its name (<see cref="ListingNames" />), its price (a sale price in the outfit's stock), the
///     count left of an offer, a tag on an empty chassis, its <see cref="HoverCard" /> (<see cref="StatCards" />), and a
///     stamp on one sold out or locked; an owned unit has the Unit Bay's tile (<see cref="NativeWidgets.UnitTile" />) with
///     its sale price as the tag; beside them the selected entry with its prices,
///     counts and standing, its buy or sell button and the rows of its card. A unit in work can't be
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

    public StatusLine? Status(Company company) => HubStatus.Market(company);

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

        var row = NativeWidgets.Row(context.Root, PaneSpacing);
        var left = HubRows.Pane(row, 2f, true);
        var tabs = NativeWidgets.Row(left, expandWidth: false);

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
        var viewTabs = new Dictionary<View, Button>();
        var viewMarks = new SelectionMarks<View>(_view, (view, marked) => TextTab.Mark(viewTabs[view], marked));
        ViewPanel shown = null!;
        shown = PanelOf(_view);
        shown.Show(true);
        BuildDetails(details);
        foreach (var (view, label) in Views.Where(view => view.View != View.Factions || shelves.Count > 0))
            viewTabs[view] = TextTab.Create(tabs, label, () => context.Change(() => Show(view)), view == _view);

        // Switches the view in place; a view's panel is made the first time it is shown and kept until the page is rebuilt.
        void Show(View view)
        {
            if (!viewMarks.Select(view))
                return;
            shown.Select(_selected, false);
            shown.Show(false);
            _view = view;
            _selected = null;
            shown = PanelOf(view);
            shown.Show(true);
            list.anchoredPosition = Vector2.zero;
            NativeWidgets.Refill(details, BuildDetails);
        }

        ViewPanel PanelOf(View view)
        {
            if (panels.TryGetValue(view, out var panel))
                return panel;
            var groups = Groups(view, context, market, shelves, reputation);
            panel = new ViewPanel(groups, FilterOf(view));
            var listings = panel.Entries.Select(entry => entry.Listing).ToList();
            panel.Bar = new MarketFilterRow(bars, panel.Filter, listings, MarketFacets.NamesOf, view is not (View.Units or View.Stock));
            panel.Body = NativeWidgets.Column(list);
            panel.Empty = NativeWidgets.Label(panel.Body, view == View.Stock && panel.Entries.Count == 0 ? "Nothing in stock" : "Nothing here",
                NativeWidgets.MutedColor);
            foreach (var group in panel.Groups)
            {
                if (group.Title != null)
                {
                    NativeWidgets.Header(panel.Body, group.Title);
                    group.Header = panel.Body.GetChild(panel.Body.childCount - 1).gameObject;
                }
                if (group.Note != null)
                    NativeWidgets.Label(panel.Body, group.Note, NativeWidgets.MutedColor);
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
            panel.Bar.Changed += () => context.Change(() =>
            {
                var selected = _selected;
                panel.Refilter(context.Company.Funds);
                DropHiddenSelection(panel);
                if (_selected != selected)
                {
                    panel.Select(selected, false);
                    NativeWidgets.Refill(details, BuildDetails);
                }

                panel.ShowTiles();
                list.anchoredPosition = Vector2.zero;
            });
            panels[view] = panel;
            return panel;
        }

        void MakeTile(ViewPanel panel, int index)
        {
            var entry = panel.Entries[index];
            var tile = entry.Tile(panel.SectionOf(index).Grid, () => context.Change(() => Select(panel, entry.Id))).Selected(entry.Id == _selected);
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
            NativeWidgets.Refill(details, BuildDetails);
        }

        void DropHiddenSelection(ViewPanel panel)
        {
            if (_selected != null && !panel.Shows(_selected))
                _selected = null;
        }

        // The selected tile's entry, or the funds when none is selected or it is gone.
        void BuildDetails(Transform column)
        {
            if (shown.Entries.FirstOrDefault(entry => entry.Id == _selected) is { } selected)
                selected.Details(column);
            else
            {
                NativeWidgets.Header(column, "Nothing Selected");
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
            View.Factions => shelves.Select(shelf => shelf.SoldHere
                ? ByKind(shelf.Faction.Name, shelf.Entries.Select(entry => ForSale(context, market, entry, reputation)))
                : new Group(shelf.Faction.Name, [], $"Sold in {SectorsOf(shelf.Faction)}")).ToList(),
            View.Units => [new Group(null, [new Section(null, company.Units.Select(unit => OwnedUnit(context, market, unit)).ToList())])],
            _ => [ByKind(null, StockEntries(context, market))]
        };
    }

    // The names of the sectors faction holds.
    private static string SectorsOf(Faction faction) =>
        string.Join(", ", OutfitWar.Current?.Sectors.Where(state => state.IsHeldBy(faction.Id)).Select(state => state.Sector.Name)
                          ?? OutfitWorld.World.Sectors.Where(sector => sector.Holder.Includes(faction.Id)).Select(sector => sector.Name));

    private static Group ByKind(string? title, IEnumerable<Entry> entries) =>
        new(title, entries.GroupBy(entry => entry.Kind).OrderBy(kinds => kinds.Key)
            .Select(kinds => new Section(MarketFacets.Label(kinds.Key), kinds.OrderBy(entry => entry.Caption, StringComparer.OrdinalIgnoreCase).ToList())).ToList());

    // An entry of a shelf: its price, the count left, a tag on an empty chassis and a stamp when it can't be bought.
    private Entry ForSale(PageContext context, Market market, ShelfEntry shelf, Reputation reputation)
    {
        var names = ListingNames.Of(market, _items!, shelf.Key);
        return new Entry($"{shelf.List}|{shelf.Key}", names.Tile, shelf.Kind, Listing(names.Full, names.Item, shelf.Kind, shelf.Price), (grid, press) =>
        {
            var tile = NativeWidgets.Tile(grid, _items!.Find(names.Item), names.Tile, press).Badge(Formats.Amount(shelf.Price));
            if (names.IsEmptyChassis)
                tile.Tag("Empty");
            if (shelf.State != ShelfState.ForSale)
                tile.Stamp(shelf.State == ShelfState.Locked ? "Locked" : "Sold Out");
            else if (shelf.Count is { } count)
                tile.Note(Formats.Times(count));
            Card(tile, context.Company, market, shelf.Key, names);
            return tile;
        }, column => BuildForSale(column, context, market, shelf, reputation, names));
    }

    private void Card(NativeTile tile, Company company, Market market, string key, ListingNames names)
    {
        if (ListingKeys.Piece(key) is { } chassis)
            StatCards.OfPiece(tile, company, _items!, OutfitDebrief.Builds(), new ChassisPiece(chassis), names.Full);
        else if (ListingKeys.Variant(key) is { } id && market.FindVariant(id) is { } offer)
            StatCards.OfVariant(tile, offer.Variant, _items!);
        else
            StatCards.OfItem(tile, _items!, key);
    }

    // The Unit Bay's tile with the sale price.
    private Entry OwnedUnit(PageContext context, Market market, UnitInstance unit) =>
        new(unit.Id.ToString(CultureInfo.InvariantCulture), unit.ToString(), ListingKind.Unit, new FilterListing(unit.ToString(), [], 0), (grid, press) =>
        {
            var tile = NativeWidgets.UnitTile(grid, context.Company, unit, _items!, press);
            if (market.SellPrice(unit) is { } price)
                tile.Tag(Formats.Amount(price));
            StatCards.OfUnit(tile, context.Company, unit, _items!);
            return tile;
        }, column => BuildUnit(column, context, market, unit));

    // The outfit's gear and chassis pieces, each with its sale price.
    private IEnumerable<Entry> StockEntries(PageContext context, Market market)
    {
        var company = context.Company;
        foreach (var gear in company.Stock.Items)
        {
            var traded = market.Find(gear.Item) is { Kind: not ContentKind.Vehicle } found ? found : null;
            var kind = (traded?.Kind ?? (_items!.Find(gear.Item) is { } data ? GameContent.KindOf(data) : null)) == ContentKind.Module ? ListingKind.Module : ListingKind.Weapon;
            var name = _items!.Name(gear.Item);
            yield return new Entry(gear.Item, name, kind, Listing(name, gear.Item, kind, 0), (grid, press) =>
            {
                var tile = Held(grid, gear.Item, name, traded == null ? null : market.SellPrice(traded), gear.Count, press);
                StatCards.OfItem(tile, _items!, gear.Item);
                return tile;
            }, column => BuildStock(column, context, market, gear.Item));
        }

        foreach (var held in company.ChassisPieces.Items)
        {
            var piece = held.Piece;
            var name = OutfitDebrief.Builds().NameOf(piece);
            var price = market.PieceSellPrice(piece.Chassis);
            yield return new Entry(PieceId + UnitAssembly.Key(piece), name, ListingKind.Piece, Listing(name, piece.Chassis, ListingKind.Piece, 0), (grid, press) =>
            {
                var tile = Held(grid, piece.Chassis, name, price, held.Count, press);
                StatCards.OfPiece(tile, context.Company, _items!, OutfitDebrief.Builds(), piece, name);
                return tile;
            }, column => BuildStockPiece(column, context, piece, name, price));
        }
    }

    // A tile of the outfit's stock with its sale price, if it is traded, and the count held.
    private NativeTile Held(Transform grid, string item, string name, int? price, int count, Action press) =>
        NativeWidgets.Tile(grid, _items!.Find(item), name, press).Badge(price is { } p ? Formats.Amount(p) : null).Note(Formats.Times(count));

    // What the filter tests of an entry: the facets of its item and its kind.
    private FilterListing Listing(string name, string item, ListingKind kind, int price)
    {
        var values = _facets!.Of(_items!.Find(item)).ToList();
        while (values.Count < MarketFacets.KindFacets)
            values.Add(null);
        values.Add(new FacetValue(MarketFacets.Label(kind), (int)kind));
        return new FilterListing(name, values, price);
    }

    private void BuildForSale(Transform column, PageContext context, Market market, ShelfEntry shelf, Reputation reputation, ListingNames names)
    {
        var company = context.Company;
        var item = names.Item;
        var variant = ListingKeys.Variant(shelf.Key) is { } id ? market.FindVariant(id)?.Variant : null;
        var piece = ListingKeys.Piece(shelf.Key) is { } chassis ? new ChassisPiece(chassis) : null;
        NativeWidgets.Header(column, names.Full);
        var table = StatTable.Create(column);
        NativeWidgets.PropertyRow(table, "Price", MercText.Scrip(shelf.Price) + (shelf.PercentOver != 0 ? $" ({MercText.Signed(shelf.PercentOver)}%)" : ""));
        if (shelf.Count is { } left)
            NativeWidgets.PropertyRow(table, "In Offer", left.ToString(CultureInfo.InvariantCulture));
        if (shelf is { State: ShelfState.Locked, FactionId: { } factionId })
        {
            var rules = reputation.Rules.Standing;
            NativeWidgets.PropertyRow(table, "Requires", rules.BandAt(rules.MarketAccess).Name, NativeWidgets.SelectedColor);
            var standing = FactionStanding.With(reputation, factionId);
            var text = $"{standing.Band}, {MercText.Signed(standing.Standing)}";
            if (HubRows.ToneColor(standing.Tone) is { } tone)
                NativeWidgets.PropertyRow(table, "Standing", text, tone);
            else
                NativeWidgets.PropertyRow(table, "Standing", text);
        }

        if (shelf.Kind == ListingKind.Unit)
            NativeWidgets.PropertyRow(table, "Owned", company.Units.Count(unit => variant != null
                ? string.Equals(unit.Variant, variant.Id, StringComparison.OrdinalIgnoreCase)
                : string.Equals(unit.Chassis, item, StringComparison.OrdinalIgnoreCase)).ToString(CultureInfo.InvariantCulture));
        else if (piece == null)
            NativeWidgets.PropertyRow(table, "Owned", company.Stock.Count(item).ToString(CultureInfo.InvariantCulture));

        NativeWidgets.PropertyRow(table, "Funds", MercText.Scrip(company.Funds));
        if (shelf.State == ShelfState.ForSale)
            NativeWidgets.Button(column, $"Buy for {MercText.Scrip(shelf.Price)}", () => Trade(context, () => Buy(shelf, item)), company.Funds >= shelf.Price);
        else
            NativeWidgets.Button(column, shelf.State == ShelfState.Locked ? "Locked" : "Sold Out", () => { }, false);

        if (variant != null)
            StatCards.Build(Stats(column), variant, _items!);
        else if (piece != null)
            StatCards.Piece(Stats(column), company, _items!, OutfitDebrief.Builds(), piece);
        else if (_items!.Find(item) is { } data)
            StatCards.Item(Stats(column), data, _items);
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
        NativeWidgets.PropertyRow(column, "Price", price is { } p ? MercText.Scrip(p) : "Not traded");
        if (price is { } sellPrice)
            NativeWidgets.Button(column, $"Sell for {MercText.Scrip(sellPrice)}", () => Trade(context, () => OutfitMarket.SellUnit(unit.Id).Description),
                company.StateOf(unit).Readiness != UnitReadiness.InWork);
        StatCards.Unit(Stats(column), company, unit, _items!);
    }

    private void BuildStock(Transform column, PageContext context, Market market, string item)
    {
        var traded = market.Find(item);
        NativeWidgets.Header(column, _items!.Name(item));
        var table = StatTable.Create(column);
        NativeWidgets.PropertyRow(table, "Price",
            traded == null || traded.Kind == ContentKind.Vehicle ? "Not traded" : MercText.Scrip(market.SellPrice(traded)));
        NativeWidgets.PropertyRow(table, "Owned", context.Company.Stock.Count(item).ToString(CultureInfo.InvariantCulture));
        NativeWidgets.PropertyRow(table, "Funds", MercText.Scrip(context.Company.Funds));
        if (traded is { Kind: not ContentKind.Vehicle })
        {
            var price = market.SellPrice(traded);
            NativeWidgets.Button(column, $"Sell for {MercText.Scrip(price)}", () => Trade(context, () => OutfitMarket.Sell(item, 1).Description));
        }

        if (_items.Find(item) is { } data)
            StatCards.Item(Stats(column), data, _items);
    }

    private void BuildStockPiece(Transform column, PageContext context, ChassisPiece piece, string name, int? price)
    {
        var company = context.Company;
        NativeWidgets.Header(column, name);
        var table = StatTable.Create(column);
        NativeWidgets.PropertyRow(table, "Price", price is { } p ? MercText.Scrip(p) : "Not traded");
        NativeWidgets.PropertyRow(table, "Funds", MercText.Scrip(company.Funds));
        if (price is { } sellPrice)
            NativeWidgets.Button(column, $"Sell for {MercText.Scrip(sellPrice)}", () => Trade(context, () => OutfitMarket.SellPieces(piece, 1).Description));
        StatCards.Piece(Stats(column), company, _items!, OutfitDebrief.Builds(), piece);
    }

    // The table for what the entry is, apart from the one of its trade.
    private static Transform Stats(Transform column)
    {
        NativeWidgets.Spacer(column, 8f);
        return StatTable.Create(column);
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
                    group.Header.SetActive(groupShown || group.Note != null);
            }

            Empty.gameObject.SetActive(_shown.Count == 0 && Groups.All(group => group.Note == null));
            Bar.Count(_shown.Count, Entries.Count, Filter.IsActive(_listings));
        }

        public void Select(string? id, bool selected)
        {
            for (var i = 0; i < Entries.Count; i++)
                if (Entries[i].Id == id && Tiles[i] is { } tile)
                    tile.Selected(selected);
        }
    }

    // A faction's sections under its name, or a view's sections without one. A note is a line of its own in place of sections.
    private sealed class Group(string? title, List<Section> sections, string? note = null)
    {
        public string? Title { get; } = title;
        public List<Section> Sections { get; } = sections;
        public string? Note { get; } = note;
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

    // An entry of the list: the id the selection holds, its caption and kind, what the filter tests, what makes its tile
    // with its hover card in a grid, given what a press does, and what shows it selected.
    private sealed class Entry(
        string id,
        string caption,
        ListingKind kind,
        FilterListing listing,
        Func<Transform, Action, NativeTile> tile,
        Action<Transform> details)
    {
        public string Id { get; } = id;
        public string Caption { get; } = caption;
        public ListingKind Kind { get; } = kind;
        public FilterListing Listing { get; } = listing;
        public Func<Transform, Action, NativeTile> Tile { get; } = tile;
        public Action<Transform> Details { get; } = details;
    }
}
