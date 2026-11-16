using System;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>
///     The hub's market: the outfit's units and stock with what the market pays for them, and the items for sale by
///     kind. Buying a chassis adds a bare unit; selling a unit returns its fitted items to stock. The selected unit
///     and a unit in work can't be sold. The latest trade is shown until the tab is left or a day passes.
/// </summary>
[Feature(OutfitMarket.FeatureName)]
internal sealed class MarketTab : IHubTab
{
    private const float ActionWidth = 360;

    private static readonly (ContentKind Kind, string Label)[] Kinds =
        [(ContentKind.Vehicle, "Chassis"), (ContentKind.Equipment, "Weapons and support"), (ContentKind.Module, "Modules")];

    private ContentKind _kind = ContentKind.Vehicle;
    private string? _lastTrade;
    private CalendarDate _lastTradeDate;
    private Func<string, string>? _names;

    public string Title => "Market";

    public int Order => 30;

    public void Draw(HubContext context)
    {
        var style = context.Style;
        var market = OutfitMarket.Current(out var unavailable);
        if (market == null)
        {
            GUILayout.Label(unavailable, style.Error);
            return;
        }

        _names ??= GameContent.Names();
        if (context.Entered || _lastTradeDate != context.Company.Date)
            _lastTrade = null;
        if (_lastTrade != null)
            GUILayout.Label(_lastTrade, style.Note);
        DrawUnits(context, market);
        GUILayout.Space(12);
        DrawStock(context, market);
        GUILayout.Space(12);
        DrawForSale(context, market);
    }

    private void DrawUnits(HubContext context, Market market)
    {
        var style = context.Style;
        GUILayout.Label("Your units", style.Heading);
        foreach (var unit in context.Company.Units)
        {
            var price = market.SellPrice(unit);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{unit} ({_names!(unit.Chassis)}, {unit.ConditionPercent}% condition, {unit.Loadout.Items.Count()} fitted)", style.Inline);
            GUILayout.FlexibleSpace();
            if (unit == context.Company.SelectedUnit)
                GUILayout.Label("Selected, can't be sold", style.Note, GUILayout.Width(ActionWidth));
            else if (context.Company.Timeline.JobOf(unit.Id) is { } job)
                GUILayout.Label($"In work until day {job.Completes.Day}, can't be sold", style.Note, GUILayout.Width(ActionWidth));
            else if (price == null)
                GUILayout.Label("Not traded", style.Note, GUILayout.Width(ActionWidth));
            else if (MenuButton.Draw($"Sell for {HubText.Scrip(price.Value)}", style.Button, GUILayout.Width(ActionWidth)))
                Trade(context, () => OutfitMarket.SellUnit(unit.Id).Description);
            GUILayout.EndHorizontal();
        }
    }

    // Runs the trade after the frame and shows what it did until the tab is left or a day passes.
    private void Trade(HubContext context, Func<string> trade) =>
        context.Run(() =>
        {
            _lastTrade = trade();
            _lastTradeDate = context.Company.Date;
        });

    private void DrawStock(HubContext context, Market market)
    {
        var style = context.Style;
        GUILayout.Label("Your stock", style.Heading);
        var items = context.Company.Stock.Items;
        if (items.Count == 0)
            GUILayout.Label("Nothing in stock.", style.Note);
        foreach (var item in items)
        {
            var traded = market.Find(item.Item);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{item.Count}x {_names!(item.Item)}", style.Inline);
            GUILayout.FlexibleSpace();
            if (traded == null || traded.Kind == ContentKind.Vehicle)
                GUILayout.Label("Not traded", style.Note, GUILayout.Width(ActionWidth));
            else if (MenuButton.Draw($"Sell 1 for {HubText.Scrip(market.SellPrice(traded))}", style.Button, GUILayout.Width(ActionWidth)))
                Trade(context, () => OutfitMarket.Sell(item.Item, 1).Description);
            GUILayout.EndHorizontal();
        }
    }

    private void DrawForSale(HubContext context, Market market)
    {
        var style = context.Style;
        GUILayout.Label("For sale", style.Heading);
        GUILayout.BeginHorizontal();
        foreach (var (kind, label) in Kinds)
            if (MenuButton.Draw(label, kind == _kind ? style.SelectedTab : style.Button, GUILayout.Height(36)))
                context.Run(() => _kind = kind);
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();

        foreach (var item in market.Items)
        {
            if (item.Kind != _kind)
                continue;

            GUILayout.BeginHorizontal();
            GUILayout.Label(item.Name, style.Inline);
            GUILayout.FlexibleSpace();
            GUI.enabled = context.Company.Funds >= item.Price;
            var label = item.Kind == ContentKind.Vehicle ? "Buy unit for" : "Buy 1 for";
            if (MenuButton.Draw($"{label} {HubText.Scrip(item.Price)}", style.Button, GUILayout.Width(ActionWidth)))
                Trade(context, () => item.Kind == ContentKind.Vehicle
                    ? $"Bought unit {OutfitMarket.BuyUnit(item.Item)}"
                    : OutfitMarket.Buy(item.Item, 1).Description);
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
    }
}
