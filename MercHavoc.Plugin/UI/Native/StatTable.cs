using System.Collections.Generic;
using MercHavoc.Core.Items;
using MercHavoc.Plugin.UI.Native.Keywords;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>A row of a <see cref="StatTable" />.</summary>
/// <param name="name">The row's name.</param>
/// <param name="value">The row's value.</param>
/// <param name="type">The game's property type, for its icon and colour; null for a row without either.</param>
/// <param name="change">What changed the value, shown in brackets at the row's end with the value in green or red; null for none.</param>
/// <param name="tooltip">What explains the name under the pointer, or null.</param>
/// <param name="color">The value's colour where it isn't white, or null.</param>
internal sealed class TableRow(string name, string value, ItemPropertyTypeData? type = null, StatChange? change = null, KeywordText? tooltip = null, Color? color = null)
{
    public string Name { get; } = name;
    public string Value { get; } = value;
    public ItemPropertyTypeData? Type { get; } = type;
    public StatChange? Change { get; } = change;
    public KeywordText? Tooltip { get; } = tooltip;
    public Color? Color { get; } = color;
}

/// <summary>
///     The table every card and detail column shows its numbers in: the game's stat rows, of one width and height without gaps,
///     in parts under centred headings.
/// </summary>
internal static class StatTable
{
    /// <summary>An empty table as wide as <paramref name="parent" />, a column its rows and headings are added to.</summary>
    public static RectTransform Create(Transform parent)
    {
        var table = NativeWidgets.Column(parent, 0f);
        table.name = "MercHavoc.StatTable";
        return table;
    }

    /// <summary>Adds <paramref name="rows" /> to <paramref name="table" />.</summary>
    public static void Rows(Transform table, IEnumerable<TableRow> rows)
    {
        foreach (var row in rows)
            Row(table, row);
    }

    /// <summary>Adds the heading <paramref name="title" /> and <paramref name="rows" /> under it to <paramref name="table" />; nothing without rows.</summary>
    public static void Part(Transform table, string title, IReadOnlyCollection<TableRow> rows)
    {
        if (rows.Count == 0)
            return;
        NativeWidgets.SubHeader(table, title);
        Rows(table, rows);
    }

    private static void Row(Transform table, TableRow row)
    {
        var card = NativeWidgets.PropertyRow(table, row.Name, row.Value, row.Type);
        if (row.Change is { } change)
            card.SetModifierValue($"({change.Text})", change.IsBetter);
        if (row.Color is { } color)
            card._valueText.color = color;
        if (row.Tooltip is { } tooltip)
            CardKeywordRows.Explain(card, tooltip);
    }
}
