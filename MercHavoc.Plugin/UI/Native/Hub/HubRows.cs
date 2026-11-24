using MercHavoc.Core.Outfits;
using TMPro;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     Layout helpers of the hub pages: text lines of fixed-width label cells and a last label taking the rest of the
///     line (for long lists, where a property row per entry would cost too much), panes sharing a row's width, and the
///     number of tiles a pane fits.
/// </summary>
internal static class HubRows
{
    /// <summary>The colour of an amount earned.</summary>
    public static readonly Color IncomeColor = new(0.55f, 0.9f, 0.55f);

    /// <summary>
    ///     Adds a row of <paramref name="cells" />, each <see cref="Cell.Width" /> wide, then <paramref name="text" /> in
    ///     the rest of the row, wrapping.
    /// </summary>
    public static RectTransform Line(Transform parent, string text, Color? color, params Cell[] cells)
    {
        var row = NativeWidgets.Row(parent, 16f, false);
        foreach (var cell in cells)
            Add(row, cell);

        var rest = NativeWidgets.Label(row, text, color);
        var restLayout = NativeWidgets.Layout(rest);
        restLayout.flexibleWidth = 1f;
        restLayout.preferredWidth = 0f;
        return row;
    }

    /// <summary>Adds <paramref name="cell" /> to <paramref name="row" />.</summary>
    public static void Add(Transform row, Cell cell)
    {
        var label = NativeWidgets.Label(row, cell.Text, cell.Color);
        var layout = NativeWidgets.Layout(label);
        layout.minWidth = layout.preferredWidth = cell.Width;
        label.alignment = cell.RightAligned ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
    }

    /// <summary>
    ///     A column in <paramref name="row" /> that takes <paramref name="weight" /> shares of the row's width whatever its
    ///     content, and with <paramref name="fillHeight" /> the row's height, for a scroll list to fill.
    /// </summary>
    public static RectTransform Pane(Transform row, float weight, bool fillHeight = false)
    {
        var column = NativeWidgets.Column(row);
        var layout = NativeWidgets.Layout(column);
        layout.minWidth = layout.preferredWidth = 0f;
        layout.flexibleWidth = weight;
        if (fillHeight)
            layout.flexibleHeight = 1f;
        return column;
    }

    /// <summary>
    ///     How many tiles fit side by side in a scroll list beside its scrollbar, in a pane taking <paramref name="share" />
    ///     of <paramref name="root" />'s width (laid out already) beside panes <paramref name="spacing" /> apart.
    /// </summary>
    public static int TileColumns(RectTransform root, float share, float spacing)
    {
        const float scrollbarWidth = 24f;
        var template = NativeTemplates.Current!.TileGrid;
        var width = (root.rect.width - spacing) * share - scrollbarWidth;
        return Mathf.Max(1, Mathf.FloorToInt((width + template.spacing.x) / (template.cellSize.x + template.spacing.x)));
    }

    /// <summary>The colour of a signed amount: <see cref="IncomeColor" /> for a gain, the refusal colour for a loss.</summary>
    public static Color? AmountColor(int amount) => amount > 0 ? IncomeColor : amount < 0 ? NativeWidgets.RefusalColor : null;

    /// <summary>The colour of <paramref name="tone" />; null for a normal one, which takes its text's colour.</summary>
    public static Color? ToneColor(StatusTone tone) => tone switch
    {
        StatusTone.Good => IncomeColor,
        StatusTone.Warning => NativeWidgets.SelectedColor,
        StatusTone.Alert => NativeWidgets.RefusalColor,
        _ => null
    };

    /// <summary><paramref name="text" /> in the colour of <paramref name="tone" />, as part of a text.</summary>
    public static string Toned(string text, StatusTone tone) =>
        ToneColor(tone) is { } color ? $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>" : text;

    /// <summary>A fixed-width cell of a <see cref="Line" />.</summary>
    internal readonly struct Cell
    {
        public Cell(string text, float width, Color? color = null, bool rightAligned = false)
        {
            Text = text;
            Width = width;
            Color = color;
            RightAligned = rightAligned;
        }

        public string Text { get; }
        public float Width { get; }
        public Color? Color { get; }
        public bool RightAligned { get; }
    }
}
