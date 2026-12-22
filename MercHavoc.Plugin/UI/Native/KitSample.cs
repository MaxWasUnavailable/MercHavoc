using System;
using System.Linq;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native.Hub;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     A page showing every widget of the kit once, filled from the running outfit, for checking the kit after a game
///     update (<c>merc tab sample</c>). Its "Refuse" button runs an action that is refused.
/// </summary>
internal static class KitSample
{
    private const int MaxTiles = 6;

    public static void Build(PageContext context)
    {
        var row = NativeWidgets.Row(context.Root, 16f);
        var left = NativeWidgets.Column(row);
        NativeWidgets.Header(left, "Widget kit");
        NativeWidgets.Label(left, $"Header, label, buttons, text tabs, filter buttons, search field, dropdown, sub-header, property rows, bar, spacer, scroll list, tiles and item properties, copied from the game's menu. Date: {context.Company.Date}.");
        var tabs = NativeWidgets.Row(left, expandWidth: false);
        TextTab.Create(tabs, "Selected View", () => { }, true);
        TextTab.Create(tabs, "Other View", () => { }, false);
        var filters = NativeWidgets.Row(left);
        NativeWidgets.FilterButton(filters, "Selected", () => { }, true);
        NativeWidgets.FilterButton(filters, "Other", () => context.Rebuild());
        var fields = NativeWidgets.Row(left);
        NativeFields.SearchField(fields, "Search", "", _ => { });
        NativeFields.Dropdown(fields, ["All", "One", "Two"], 0, _ => { });
        var buttons = NativeWidgets.Row(left);
        NativeWidgets.Button(buttons, "Refuse", () => context.Run(() => throw new InvalidOperationException("Refused: this is how a refusal shows.")));
        NativeWidgets.Button(buttons, "Disabled", () => { }, false);
        NativeWidgets.SecondaryButton(buttons, "Secondary", () => { });
        NativeWidgets.SubHeader(left, "Properties");
        NativeWidgets.PropertyRow(left, "Scrip", context.Company.Funds.ToString());
        NativeWidgets.PropertyRow(left, "Units", context.Company.Units.Count.ToString()).SetModifierValue("+0", true);
        NativeWidgets.PropertyRow(left, "A property with a name too long for its column",
            "and a value too long for its column, so the row grows to fit both");
        NativeWidgets.Bar(left, 0.5f, 0.8f, HubRows.IncomeColor, [0.5f]);
        NativeWidgets.Spacer(left, 12f);
        var list = NativeWidgets.ScrollList(left);
        foreach (var entry in context.Company.Ledger.Recent(30))
            NativeWidgets.Label(list, $"Day {entry.Date.Day}: {entry.Description} ({entry.Amount:+0;-0;0})", NativeWidgets.MutedColor);

        var right = NativeWidgets.Column(row);
        NativeWidgets.Header(right, "Tiles");
        var grid = NativeWidgets.TileGrid(right);
        var items = GameItems.Load();
        var selected = context.Company.Units.FirstOrDefault();
        foreach (var unit in context.Company.Units.Take(MaxTiles))
            NativeWidgets.Tile(grid, items.Find(unit.Chassis), $"#{unit.Id} {unit.Name}", () => { })
                .Selected(unit == selected)
                .Badge($"{unit.ConditionPercent}%");
        foreach (var gear in context.Company.Stock.Items.Take(MaxTiles))
            NativeWidgets.Tile(grid, items.Find(gear.Item), items.Name(gear.Item), () => { })
                .Badge($"x{gear.Count}");
        if (selected != null && items.Find(selected.Chassis) is { } selectedChassis)
        {
            NativeWidgets.Header(right, selectedChassis.ItemName);
            NativeWidgets.ItemProperties(right, selectedChassis);
        }
    }
}
