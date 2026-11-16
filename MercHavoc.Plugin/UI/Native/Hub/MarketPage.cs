using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
///     The Hub tab's market: filter buttons for the items for sale by kind (chassis, weapons and support, modules) and
///     for the outfit's units and stock, a tile per entry with its price, condition or count, and beside them the
///     selected entry with its prices, its buy or sell button and the game's stats of the item. The chassis view lists
///     each chassis followed by its variants; a variant shows its traits and loadout, and a unit its traits. Buying a chassis adds a bare unit and buying a
///     variant a unit with the variant's loadout fitted; selling a unit returns its fitted items to stock. The selected unit and a unit in work can't be sold,
///     and a buy the funds don't cover is disabled. The latest trade is shown until the tab is left or a day passes.
/// </summary>
[Feature(OutfitMarket.FeatureName)]
internal sealed class MarketPage : IHubPage
{
    private const float FilterWidth = 260f;
    private const float PaneSpacing = 24f;
    private const string VariantPrefix = "variant:";

    private static readonly (View View, string Label)[] Views =
        [(View.Chassis, "Chassis"), (View.Equipment, "Weapons and support"), (View.Modules, "Modules"), (View.Units, "Your units"), (View.Stock, "Your stock")];

    private View _view;
    private string? _selected;
    private string? _lastTrade;
    private CalendarDate _lastTradeDate;
    private GameItems? _items;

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
            _items = GameItems.Load();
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
            NativeWidgets.Layout(NativeWidgets.FilterButton(filters, label, () => context.Run(() => Show(context, view)), view == _view)).preferredWidth = FilterWidth;
        if (_lastTrade != null)
            NativeWidgets.Label(left, _lastTrade, NativeWidgets.MutedColor);
        var list = NativeWidgets.ScrollList(left);
        var entries = Entries(context.Company, market);
        if (entries.Count == 0)
            NativeWidgets.Label(list, _view == View.Stock ? "Nothing in stock." : "Nothing here.", NativeWidgets.MutedColor);
        var grid = NativeWidgets.TileGrid(list, HubRows.TileColumns(context.Root, 2f / 3f, PaneSpacing));
        foreach (var (id, item, caption, badge) in entries)
            NativeWidgets.Tile(grid, _items!.Find(item), caption, () => context.Run(() => _selected = id)).Badge(badge).Selected(id == _selected);

        BuildDetails(HubRows.Pane(row, 1f), context, market);
    }

    private void Show(PageContext context, View view)
    {
        if (view == _view)
            return;
        _view = view;
        _selected = null;
        context.ScrollToTop();
    }

    // The view's tiles: the id the selection holds, the item shown, the caption and the badge.
    private List<(string Id, string Item, string Caption, string Badge)> Entries(Company company, Market market) => _view switch
    {
        View.Units => company.Units.Select(u => (u.Id.ToString(CultureInfo.InvariantCulture), u.Chassis, u.ToString(), $"{u.ConditionPercent}%")).ToList(),
        View.Stock => company.Stock.Items.Select(g => (g.Item, g.Item, _items!.Name(g.Item), $"x{g.Count}")).ToList(),
        View.Chassis => ChassisEntries(market),
        _ => market.Items.Where(i => i.Kind == KindOf(_view)).Select(Entry).ToList()
    };

    // Each chassis for sale followed by its variants; variants of a chassis that isn't sold bare come last.
    private static List<(string Id, string Item, string Caption, string Badge)> ChassisEntries(Market market)
    {
        var variants = market.Variants.ToLookup(offer => offer.Variant.Chassis, StringComparer.OrdinalIgnoreCase);
        var entries = new List<(string, string, string, string)>();
        foreach (var chassis in market.Items.Where(i => i.Kind == ContentKind.Vehicle))
        {
            entries.Add(Entry(chassis));
            entries.AddRange(variants[chassis.Item].Select(Entry));
        }

        entries.AddRange(market.Variants.Where(offer => market.Find(offer.Variant.Chassis) is not { Kind: ContentKind.Vehicle }).Select(Entry));
        return entries;
    }

    private static (string, string, string, string) Entry(MarketItem item) => (item.Item, item.Item, item.Name, Formats.Amount(item.Price));

    private static (string, string, string, string) Entry(MarketVariant offer) =>
        (VariantPrefix + offer.Variant.Id, offer.Variant.Chassis, offer.Variant.Name, Formats.Amount(offer.Price));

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
                NativeWidgets.Label(column, "Select a tile to see its price.", NativeWidgets.MutedColor);
                break;
        }
    }

    private void BuildForSale(Transform column, PageContext context, MarketItem item)
    {
        var company = context.Company;
        var unit = item.Kind == ContentKind.Vehicle;
        NativeWidgets.Header(column, item.Name);
        NativeWidgets.PropertyRow(column, "Price", MercText.Scrip(item.Price));
        NativeWidgets.PropertyRow(column, unit ? "Owned" : "In stock",
            (unit ? company.Units.Count(u => string.Equals(u.Chassis, item.Item, StringComparison.OrdinalIgnoreCase)) : company.Stock.Count(item.Item)).ToString());
        NativeWidgets.PropertyRow(column, "Funds", MercText.Scrip(company.Funds));
        var affordable = company.Funds >= item.Price;
        Action buy = unit
            ? () => Trade(context, () => $"Bought unit {OutfitMarket.BuyUnit(item.Item)}")
            : () => Trade(context, () => OutfitMarket.Buy(item.Item, 1).Description);
        NativeWidgets.Button(column, $"{(unit ? "Buy unit for" : "Buy 1 for")} {MercText.Scrip(item.Price)}", buy, affordable);
        if (!affordable)
            NativeWidgets.Label(column, "The funds don't cover it.", NativeWidgets.MutedColor);
        if (unit)
            NativeWidgets.Label(column, "A bare chassis, with nothing fitted.", NativeWidgets.MutedColor);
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
        NativeWidgets.Button(column, $"Buy unit for {MercText.Scrip(offer.Price)}", () => Trade(context, () => $"Bought unit {OutfitMarket.BuyVariant(variant.Id)}"),
            affordable);
        if (!affordable)
            NativeWidgets.Label(column, "The funds don't cover it.", NativeWidgets.MutedColor);
        NativeWidgets.Label(column, "Comes with its loadout fitted.", NativeWidgets.MutedColor);
        UnitDetail.Traits(column, variant.Changes.Traits);
        UnitDetail.Loadout(column, variant.Loadout, _items!);
        Properties(column, variant.Chassis);
    }

    private void BuildUnit(Transform column, PageContext context, Market market, Core.Units.UnitInstance unit)
    {
        var company = context.Company;
        var price = market.SellPrice(unit);
        NativeWidgets.Header(column, unit.ToString());
        NativeWidgets.PropertyRow(column, "Chassis", _items!.Name(unit.Chassis));
        NativeWidgets.PropertyRow(column, "Condition", $"{unit.ConditionPercent}%");
        NativeWidgets.PropertyRow(column, "Fitted items", unit.Loadout.Items.Count().ToString());
        NativeWidgets.PropertyRow(column, "Sells for", price is { } p ? MercText.Scrip(p) : "not traded");
        var reason = unit == company.SelectedUnit ? "The selected unit can't be sold."
            : company.StateOf(unit) is { Readiness: UnitReadiness.InWork } state ? $"{MercText.State(state)}; it can't be sold."
            : null;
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
        NativeWidgets.PropertyRow(column, "In stock", context.Company.Stock.Count(item).ToString());
        if (traded == null || traded.Kind == ContentKind.Vehicle)
            NativeWidgets.PropertyRow(column, "Sells for", "not traded");
        else
        {
            var price = market.SellPrice(traded);
            NativeWidgets.PropertyRow(column, "Sells for", MercText.Scrip(price));
            NativeWidgets.Button(column, $"Sell 1 for {MercText.Scrip(price)}", () => Trade(context, () => OutfitMarket.Sell(item, 1).Description));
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
}
