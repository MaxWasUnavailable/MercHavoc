using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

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
        NativeWidgets.Label(left, $"Header, label, buttons, filter buttons, sub-header, property rows, spacer, scroll list, tiles and item properties, copied from the game's menu. Date: {context.Company.Date}.");
        var filters = NativeWidgets.Row(left);
        NativeWidgets.FilterButton(filters, "Selected", () => { }, true);
        NativeWidgets.FilterButton(filters, "Other", () => context.Rebuild());
        var buttons = NativeWidgets.Row(left);
        NativeWidgets.Button(buttons, "Refuse", () => context.Run(() => throw new InvalidOperationException("Refused: this is how a refusal shows.")));
        NativeWidgets.Button(buttons, "Disabled", () => { }, false);
        NativeWidgets.SubHeader(left, "Properties");
        NativeWidgets.PropertyRow(left, "Scrip", context.Company.Funds.ToString());
        NativeWidgets.PropertyRow(left, "Units", context.Company.Units.Count.ToString()).SetModifierValue("+0", true);
        NativeWidgets.Spacer(left, 12f);
        var list = NativeWidgets.ScrollList(left);
        foreach (var entry in context.Company.Ledger.Recent(30))
            NativeWidgets.Label(list, $"Day {entry.Date.Day}: {entry.Description} ({entry.Amount:+0;-0;0})", NativeWidgets.MutedColor);

        var right = NativeWidgets.Column(row);
        NativeWidgets.Header(right, "Tiles");
        var grid = NativeWidgets.TileGrid(right);
        var items = Items();
        var selected = context.Company.SelectedUnit;
        foreach (var unit in context.Company.Units.Take(MaxTiles))
            NativeWidgets.Tile(grid, items.TryGetValue(unit.Chassis, out var chassis) ? chassis : null, $"#{unit.Id} {unit.Name}", () => { })
                .Selected(unit == selected)
                .Badge($"{unit.ConditionPercent}%");
        foreach (var gear in context.Company.Stock.Items.Take(MaxTiles))
            NativeWidgets.Tile(grid, items.TryGetValue(gear.Item, out var item) ? item : null, item != null ? item.ItemName : gear.Item, () => { })
                .Badge($"x{gear.Count}");
        if (selected != null && items.TryGetValue(selected.Chassis, out var selectedChassis))
        {
            NativeWidgets.Header(right, selectedChassis.ItemName);
            NativeWidgets.ItemProperties(right, selectedChassis);
        }
    }

    private static Dictionary<string, ItemData> Items()
    {
        var items = new Dictionary<string, ItemData>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Resources.FindObjectsOfTypeAll<ItemData>().Where(i => i != null && !string.IsNullOrEmpty(i.UnlockGuid)))
            items.TryAdd(item.UnlockGuid, item);
        return items;
    }
}
