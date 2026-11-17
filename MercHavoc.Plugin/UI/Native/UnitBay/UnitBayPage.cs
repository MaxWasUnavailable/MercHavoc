using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using UnityEngine.UI;
using Bay = MercHavoc.Plugin.Units.UnitBay;

namespace MercHavoc.Plugin.UI.Native.UnitBay;

/// <summary>
///     The Unit Bay tab: the outfit's units, stock and chassis pieces as tiles under the filters Units, Weapons, Modules
///     and Pieces (its sub-pages), and a detail column for the tile shown. A unit tile shows the chassis picture tinted by
///     its damage (<see cref="SectionPicture" />), "#id name", the condition and, for a unit in work, the Unit Bay's cogwheel
///     with the days left (<see cref="NativeWidgets.UnitTile" />); clicking a tile shows it in the detail column and frames
///     it. Without a tile shown, the detail column shows the filter's first entry.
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
        foreach (var filter in (BayFilter[])Enum.GetValues(typeof(BayFilter)))
            NativeWidgets.FilterButton(filters, filter.ToString(), () => context.Run(() =>
            {
                Show(filter);
                context.ScrollToTop();
            }), filter == _filter);
        var tiles = NativeWidgets.ScrollList(list);

        var detailColumn = NativeWidgets.Column(row);
        var layout = NativeWidgets.Layout(detailColumn);
        layout.flexibleWidth = 0f;
        layout.preferredWidth = DetailWidth;
        var detail = NativeWidgets.ScrollList(detailColumn);

        if (_filter == BayFilter.Units)
            BuildUnits(context, tiles, detail, _items);
        else
            BuildItems(context, tiles, detail, _items);
    }

    private void Show(BayFilter filter)
    {
        _filter = filter;
        _shownItem = null;
    }

    private void BuildUnits(PageContext context, Transform tiles, Transform detail, GameItems items)
    {
        var company = context.Company;
        if (company.Units.Count == 0)
        {
            NativeWidgets.Label(tiles, "The outfit has no units.");
            return;
        }

        var shown = company.Units.FirstOrDefault(u => u.Id == _shownUnit) ?? company.Units[0];
        var grid = NativeWidgets.TileGrid(tiles, Columns);
        foreach (var unit in company.Units)
        {
            var tile = NativeWidgets.UnitTile(grid, company, unit, items, () => context.Run(() => _shownUnit = unit.Id));
            if (unit == shown)
                tile.Frame();
        }

        UnitDetail.Build(context, detail, shown, items);
    }

    private void BuildItems(PageContext context, Transform tiles, Transform detail, GameItems items)
    {
        var entries = Entries(context.Company, items);
        if (entries.Count == 0)
        {
            NativeWidgets.Label(tiles, _filter == BayFilter.Pieces ? "The outfit has no chassis pieces." : "Nothing in stock.");
            return;
        }

        var shown = entries.FirstOrDefault(e => string.Equals(e.Item, _shownItem, StringComparison.OrdinalIgnoreCase)) ?? entries[0];
        var grid = NativeWidgets.TileGrid(tiles, Columns);
        foreach (var entry in entries)
        {
            var tile = NativeWidgets.Tile(grid, items.Find(entry.Item), items.Name(entry.Item), () => context.Run(() => _shownItem = entry.Item))
                .Badge(entry.Badge);
            if (entry == shown)
                tile.Frame();
        }

        NativeWidgets.Header(detail, items.Name(shown.Item));
        NativeWidgets.PropertyRow(detail, shown.CountName, shown.Count);
        if (_filter == BayFilter.Pieces)
            NativeWidgets.Label(detail, "A full set of pieces assembles a unit of the chassis.", NativeWidgets.MutedColor);
        var item = items.Find(shown.Item);
        if (item != null)
            NativeWidgets.ItemProperties(detail, item);
    }

    // The filter's items in stock or chassis pieces, by name, with the badge and count row each shows.
    private List<Entry> Entries(Company company, GameItems items)
    {
        if (_filter == BayFilter.Pieces)
        {
            var salvage = OutfitDebrief.Rules?.Salvage;
            return company.ChassisPieces.Items
                .OrderBy(p => items.Name(p.Item), StringComparer.OrdinalIgnoreCase)
                .Select(p => salvage == null
                    ? new Entry(p.Item, $"x{p.Count}", "Pieces", p.Count.ToString())
                    : new Entry(p.Item, $"{p.Count}/{salvage.PiecesFor(p.Item)}", "Pieces", $"{p.Count} of {salvage.PiecesFor(p.Item)}"))
                .ToList();
        }

        var modules = _filter == BayFilter.Modules;
        return company.Stock.Items
            .Where(g => (items.Find(g.Item) is ModuleItemData) == modules)
            .OrderBy(g => items.Name(g.Item), StringComparer.OrdinalIgnoreCase)
            .Select(g => new Entry(g.Item, $"x{g.Count}", "In stock", g.Count.ToString()))
            .ToList();
    }

    // An item tile: its badge, and the name and value of its count row in the detail column.
    private sealed class Entry(string item, string badge, string countName, string count)
    {
        public string Item { get; } = item;
        public string Badge { get; } = badge;
        public string CountName { get; } = countName;
        public string Count { get; } = count;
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
