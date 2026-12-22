using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;
using UnityEngine.UI;
using Bay = MercHavoc.Plugin.Units.UnitBay;

namespace MercHavoc.Plugin.UI.Native.UnitBay;

/// <summary>
///     The Unit Bay tab: the outfit's units, stock and chassis pieces as tiles under the filters Units, Weapons, Modules
///     and Pieces (its sub-pages), and a detail column for the tile shown. A unit tile shows the chassis picture tinted by
///     its damage (<see cref="SectionPicture" />), "#id name", the condition and, for a unit in work, the Unit Bay's cogwheel
///     with the days left (<see cref="NativeWidgets.UnitTile" />); hovering a tile shows its <see cref="HoverCard" />
///     (<see cref="StatCards" />), and clicking it shows it in the detail column and frames it; a click on a filter or a
///     tile changes only the tiles, the frames and the detail column. Without a tile shown, the detail column shows the
///     filter's first entry. A chassis piece tile's detail has "Assemble", enabled while the stock holds a full set of that
///     kind (<see cref="UnitAssembly" />), which shows the assembled unit under Units.
/// </summary>
[Feature(Bay.FeatureName)]
internal sealed class UnitBayPage : ITabPage
{
    private const int Columns = 7;
    private const float Spacing = 16f;
    private const float DetailWidth = 660f;

    private BayFilter _filter = BayFilter.Units;
    private int? _shownUnit;
    private string? _shownItem;
    private GameItems? _items;
    private bool _subPageSelected;

    public MenuTab Tab => MenuTab.Bay;

    public IReadOnlyList<string> SubPages { get; } = Enum.GetNames(typeof(BayFilter));

    public bool SelectSubPage(string name)
    {
        if (!Enum.TryParse<BayFilter>(name, true, out var filter) || !Enum.IsDefined(typeof(BayFilter), filter))
            return false;
        Show(filter);
        _subPageSelected = true;
        return true;
    }

    public void Build(PageContext context)
    {
        if (context.Entered || _items == null)
        {
            // A sub-page selected for this visit (merc tab bay <filter>) is kept; anything else starts over.
            if (!_subPageSelected)
                Show(BayFilter.Units);
            _shownUnit = null;
            _items = GameItems.Load();
        }

        _subPageSelected = false;

        var row = NativeWidgets.Row(context.Root, Spacing, false);
        var list = NativeWidgets.Column(row);
        var filters = NativeWidgets.Row(list);
        SelectionMarks<BayFilter> marks = null!;
        RectTransform tiles = null!, detail = null!;
        marks = NativeWidgets.FilterButtons(filters, _filter, filter => context.Change(() =>
        {
            if (!marks.Select(filter))
                return;
            Show(filter);
            NativeWidgets.Clear(tiles);
            NativeWidgets.Clear(detail);
            BuildTiles(context, tiles, detail, _items);
            tiles.anchoredPosition = detail.anchoredPosition = Vector2.zero;
        }));
        tiles = NativeWidgets.ScrollList(list);

        var detailColumn = NativeWidgets.Column(row);
        var layout = NativeWidgets.Layout(detailColumn);
        layout.flexibleWidth = 0f;
        layout.preferredWidth = DetailWidth;
        detail = NativeWidgets.ScrollList(detailColumn);
        BuildTiles(context, tiles, detail, _items);
    }

    // The filter's tiles, and the detail of the one shown.
    private void BuildTiles(PageContext context, RectTransform tiles, RectTransform detail, GameItems items)
    {
        if (_filter == BayFilter.Units)
            BuildUnits(context, tiles, detail, items);
        else
            BuildItems(context, tiles, detail, items);
    }

    private void Show(BayFilter filter)
    {
        _filter = filter;
        _shownItem = null;
    }

    private void BuildUnits(PageContext context, Transform tiles, RectTransform detail, GameItems items)
    {
        var company = context.Company;
        if (company.Units.Count == 0)
        {
            NativeWidgets.Label(tiles, "No units");
            return;
        }

        var shown = company.Units.FirstOrDefault(u => u.Id == _shownUnit) ?? company.Units[0];
        var grid = NativeWidgets.TileGrid(tiles, Columns);
        var tileOf = new Dictionary<int, NativeTile>();
        var frames = new SelectionMarks<int>(shown.Id, (id, framed) => tileOf[id].Framed(framed));
        foreach (var unit in company.Units)
        {
            tileOf[unit.Id] = NativeWidgets.UnitTile(grid, company, unit, items, () => context.Change(() =>
            {
                _shownUnit = unit.Id;
                if (frames.Select(unit.Id))
                    NativeWidgets.Refill(detail, column => UnitDetail.Build(context, column, unit, items));
            })).Framed(unit == shown);
            StatCards.OfUnit(tileOf[unit.Id], company, unit, items);
        }

        UnitDetail.Build(context, detail, shown, items);
    }

    private void BuildItems(PageContext context, Transform tiles, RectTransform detail, GameItems items)
    {
        var entries = Entries(context.Company, items);
        if (entries.Count == 0)
        {
            NativeWidgets.Label(tiles, _filter == BayFilter.Pieces ? "No chassis pieces" : "Nothing in stock");
            return;
        }

        var shown = entries.FirstOrDefault(e => string.Equals(e.Key, _shownItem, StringComparison.OrdinalIgnoreCase)) ?? entries[0];
        var grid = NativeWidgets.TileGrid(tiles, Columns);
        ChassisBuilds? builds = null;
        var tileOf = new Dictionary<Entry, NativeTile>();
        var frames = new SelectionMarks<Entry>(shown, (entry, framed) => tileOf[entry].Framed(framed));
        foreach (var entry in entries)
        {
            var tile = tileOf[entry] = NativeWidgets.Tile(grid, items.Find(entry.Item), entry.Name, () => context.Change(() =>
            {
                _shownItem = entry.Key;
                if (frames.Select(entry))
                    NativeWidgets.Refill(detail, column => BuildDetail(context, column, entry, items));
            })).Badge(entry.Badge).Framed(entry == shown);
            if (entry.Piece is { } pieces)
                StatCards.OfPiece(tile, items, builds ??= OutfitDebrief.Builds(), pieces, entry.Name);
            else
                StatCards.OfItem(tile, items, entry.Item);
        }

        BuildDetail(context, detail, shown, items);
    }

    // The detail column of an item in stock or a kind of chassis piece.
    private void BuildDetail(PageContext context, Transform detail, Entry shown, GameItems items)
    {
        NativeWidgets.Header(detail, shown.Name);
        NativeWidgets.PropertyRow(detail, shown.CountName, shown.Count);
        if (shown.Piece is { } piece)
            NativeWidgets.Button(detail, "Assemble", () => context.Run(() => ShowAssembled(context, piece)), shown.Complete);
        var item = items.Find(shown.Item);
        if (item != null)
            NativeWidgets.ItemProperties(detail, item);
    }

    // Assembles a unit from a full set of the piece's kind and shows it under Units.
    private void ShowAssembled(PageContext context, ChassisPiece piece)
    {
        var unit = UnitAssembly.Assemble(piece);
        Show(BayFilter.Units);
        _shownUnit = unit.Id;
        context.ScrollToTop();
    }

    // The filter's items in stock or chassis pieces, by name, with the badge and count row each shows. Chassis pieces
    // are named by their variant's designation, else their chassis's name.
    private List<Entry> Entries(Company company, GameItems items)
    {
        if (_filter == BayFilter.Pieces)
        {
            var builds = OutfitDebrief.Builds();
            return company.ChassisPieces.Items
                .Select(p => (Pieces: p, Name: builds.NameOf(p.Piece)))
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(p =>
                {
                    var (piece, count) = (p.Pieces.Piece, p.Pieces.Count);
                    var key = UnitAssembly.Key(piece);
                    return UnitAssembly.Needed(piece) is { } needed
                        ? new Entry(key, piece.Chassis, p.Name, $"{count}/{needed}", "Pieces", $"{count} of {needed}", piece, count >= needed)
                        : new Entry(key, piece.Chassis, p.Name, $"x{count}", "Pieces", count.ToString(), piece, false);
                })
                .ToList();
        }

        var modules = _filter == BayFilter.Modules;
        return company.Stock.Items
            .Where(g => (items.Find(g.Item) is ModuleItemData) == modules)
            .OrderBy(g => items.Name(g.Item), StringComparer.OrdinalIgnoreCase)
            .Select(g => new Entry(g.Item, g.Item, items.Name(g.Item), $"x{g.Count}", "In Stock", g.Count.ToString(), null, false))
            .ToList();
    }

    // An item tile: what it is shown by (its key), its item's picture and properties, its name and badge, the name and
    // value of its count row in the detail column, and for chassis pieces what they are of and whether they make a full set.
    private sealed class Entry(string key, string item, string name, string badge, string countName, string count, ChassisPiece? piece, bool complete)
    {
        public string Key { get; } = key;
        public string Item { get; } = item;
        public string Name { get; } = name;
        public string Badge { get; } = badge;
        public string CountName { get; } = countName;
        public string Count { get; } = count;
        public ChassisPiece? Piece { get; } = piece;
        public bool Complete { get; } = complete;
    }
}

/// <summary>The unit bay's filters, which are also its sub-pages.</summary>
internal enum BayFilter
{
    Units,
    Weapons,
    Modules,
    Pieces
}
