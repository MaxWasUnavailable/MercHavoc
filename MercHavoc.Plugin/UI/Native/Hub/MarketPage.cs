using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Hub;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's market: filter buttons for the items for sale by kind (chassis, weapons and support, modules) and
///     for the outfit's units and stock, a tile per entry with its price, condition or count, and beside them the
///     selected entry with its prices, its buy or sell button and the game's stats of the item. Buying a chassis adds a
///     bare unit; selling a unit returns its fitted items to stock. The selected unit and a unit in work can't be sold,
///     and a buy the funds don't cover is disabled. The latest trade is shown until the tab is left or a day passes.
/// </summary>
[Feature(OutfitMarket.FeatureName)]
internal sealed class MarketPage : IHubPage
{
    private const float FilterWidth = 260f;
    private const float PaneSpacing = 24f;

    private static readonly (View View, string Label)[] Views =
        [(View.Chassis, "Chassis"), (View.Equipment, "Weapons and support"), (View.Modules, "Modules"), (View.Units, "Your units"), (View.Stock, "Your stock")];

    private readonly ScrollMemory _tiles = new();
    private View _view;
    private string? _selected;
    private string? _lastTrade;
    private CalendarDate _lastTradeDate;
    private ItemLookup? _items;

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
        if (context.Entered || _items == null)
        {
            _view = View.Chassis;
            _selected = null;
            _lastTrade = null;
            _items = new ItemLookup();
            _tiles.Forget();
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
            NativeWidgets.Layout(NativeWidgets.FilterButton(filters, label, () => context.Run(() => Show(view)), view == _view)).preferredWidth = FilterWidth;
        if (_lastTrade != null)
            NativeWidgets.Label(left, _lastTrade, NativeWidgets.MutedColor);
        var list = _tiles.List(left);
        var entries = Entries(context.Company, market);
        if (entries.Count == 0)
            NativeWidgets.Label(list, _view == View.Stock ? "Nothing in stock." : "Nothing here.", NativeWidgets.MutedColor);
        var grid = NativeWidgets.TileGrid(list, HubRows.TileColumns(context.Root, 2f / 3f, PaneSpacing));
        foreach (var (id, item, caption, badge) in entries)
            NativeWidgets.Tile(grid, _items!.Find(item), caption, () => context.Run(() => _selected = id)).Badge(badge).Selected(id == _selected);

        BuildDetails(HubRows.Pane(row, 1f), context, market);
        _tiles.Restore(context.Root);
    }

    private void Show(View view)
    {
        if (view == _view)
            return;
        _view = view;
        _selected = null;
        _tiles.Forget();
    }


    // The view's tiles: the id the selection holds, the item shown, the caption and the badge.
    private List<(string Id, string Item, string Caption, string Badge)> Entries(Company company, Market market) => _view switch
    {
        View.Units => company.Units.Select(u => (u.Id.ToString(CultureInfo.InvariantCulture), u.Chassis, u.ToString(), $"{u.ConditionPercent}%")).ToList(),
        View.Stock => company.Stock.Items.Select(g => (g.Item, g.Item, _items!.Name(g.Item), $"x{g.Count}")).ToList(),
        _ => market.Items.Where(i => i.Kind == KindOf(_view)).Select(i => (i.Item, i.Item, i.Name, Amount(i.Price))).ToList()
    };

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
            case View.Chassis or View.Equipment or View.Modules when _selected != null && market.Find(_selected) is { } item:
                BuildForSale(column, context, item);
                break;
            default:
                NativeWidgets.Header(column, "Market");
                NativeWidgets.PropertyRow(column, "Funds", HubText.Scrip(company.Funds));
                NativeWidgets.Label(column, "Select a tile to see its price.", NativeWidgets.MutedColor);
                break;
        }
    }

    private void BuildForSale(Transform column, PageContext context, MarketItem item)
    {
        var company = context.Company;
        var unit = item.Kind == ContentKind.Vehicle;
        NativeWidgets.Header(column, item.Name);
        NativeWidgets.PropertyRow(column, "Price", HubText.Scrip(item.Price));
        NativeWidgets.PropertyRow(column, unit ? "Owned" : "In stock",
            (unit ? company.Units.Count(u => string.Equals(u.Chassis, item.Item, StringComparison.OrdinalIgnoreCase)) : company.Stock.Count(item.Item)).ToString());
        NativeWidgets.PropertyRow(column, "Funds", HubText.Scrip(company.Funds));
        var affordable = company.Funds >= item.Price;
        Action buy = unit
            ? () => Trade(context, () => $"Bought unit {OutfitMarket.BuyUnit(item.Item)}")
            : () => Trade(context, () => OutfitMarket.Buy(item.Item, 1).Description);
        NativeWidgets.Button(column, $"{(unit ? "Buy unit for" : "Buy 1 for")} {HubText.Scrip(item.Price)}", buy, affordable);
        if (!affordable)
            NativeWidgets.Label(column, "The funds don't cover it.", NativeWidgets.MutedColor);
        Properties(column, item.Item);
    }

    private void BuildUnit(Transform column, PageContext context, Market market, Core.Units.UnitInstance unit)
    {
        var company = context.Company;
        var price = market.SellPrice(unit);
        NativeWidgets.Header(column, unit.ToString());
        NativeWidgets.PropertyRow(column, "Chassis", _items!.Name(unit.Chassis));
        NativeWidgets.PropertyRow(column, "Condition", $"{unit.ConditionPercent}%");
        NativeWidgets.PropertyRow(column, "Fitted items", unit.Loadout.Items.Count().ToString());
        NativeWidgets.PropertyRow(column, "Sells for", price is { } p ? HubText.Scrip(p) : "not traded");
        var reason = unit == company.SelectedUnit ? "The selected unit can't be sold."
            : company.Timeline.JobOf(unit.Id) is { } job ? $"In work until day {job.Completes.Day}; it can't be sold."
            : null;
        if (price is { } sellPrice)
            NativeWidgets.Button(column, $"Sell for {HubText.Scrip(sellPrice)}", () => Trade(context, () => OutfitMarket.SellUnit(unit.Id).Description), reason == null);
        if (reason != null)
            NativeWidgets.Label(column, reason, NativeWidgets.MutedColor);
        Properties(column, unit.Chassis);
    }

    private void BuildStock(Transform column, PageContext context, Market market, string item)
    {
        var traded = market.Find(item);
        NativeWidgets.Header(column, _items!.Name(item));
        NativeWidgets.PropertyRow(column, "In stock", context.Company.Stock.Count(item).ToString());
        if (traded == null || traded.Kind == ContentKind.Vehicle)
            NativeWidgets.PropertyRow(column, "Sells for", "not traded");
        else
        {
            var price = market.SellPrice(traded);
            NativeWidgets.PropertyRow(column, "Sells for", HubText.Scrip(price));
            NativeWidgets.Button(column, $"Sell 1 for {HubText.Scrip(price)}", () => Trade(context, () => OutfitMarket.Sell(item, 1).Description));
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

    private static string Amount(int scrip) => scrip.ToString("N0", CultureInfo.InvariantCulture);
}
