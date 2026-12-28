using System;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The rows of the Pilots page's lists: a framed button with the face, the name over a line, the level of each skill in a
///     column of its own and, for a candidate, the fee; and the line over them that names the columns.
/// </summary>
internal static class PilotRow
{
    private const float Height = 87f;
    private const float FaceWidth = 72f;
    private const float FaceTop = 5f;
    private const int FaceLeft = 14;
    private const int Right = 14;
    private const float Spacing = 20f;
    private const float FrameWidth = 2f;
    private const float SelectedFrameWidth = 4f;
    private const float NameSize = 24f;
    private const float SmallestName = 17f;
    private const float LineSize = 18f;
    private const float LevelSize = 26f;
    private const float FeeSize = 22f;
    private const float HeaderSize = 16f;
    private const float ColumnWidth = 96f;
    private const float NarrowColumnWidth = 80f;
    private const float FeeWidth = 84f;

    private static readonly Color FrameColor = new(1f, 1f, 1f, 0.4f);

    /// <summary>The skills in the order of their columns.</summary>
    public static readonly PilotSkill[] Skills = (PilotSkill[])Enum.GetValues(typeof(PilotSkill));

    /// <summary>Adds the names of the columns to <paramref name="list" />, for candidates with <paramref name="fees" />.</summary>
    public static void Header(Transform list, bool fees)
    {
        var row = NativeWidgets.Row(list, 0f, false);
        row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(0, Right, 0, 0);
        NativeWidgets.Spacer(row, 0f).flexibleWidth = 1f;
        foreach (var skill in Skills)
            Cell(row, skill.ToString(), HeaderSize, NativeWidgets.MutedColor, WidthOf(fees), TextAlignmentOptions.Center);
        if (fees)
            Cell(row, "Fee", HeaderSize, NativeWidgets.MutedColor, FeeWidth, TextAlignmentOptions.Right);
    }

    /// <summary>
    ///     Adds the row of <paramref name="who" />, shown as <paramref name="name" /> over <paramref name="line" />, to
    ///     <paramref name="list" />, with the <paramref name="fee" /> of a candidate; pressing it runs <paramref name="onClick" />.
    ///     Returns what marks it as the selected one or not.
    /// </summary>
    public static Action<bool> Create(Transform list, FaceBook faces, PilotProfile who, string name, StatusLine line, (int Amount, bool Covered)? fee, Action onClick)
    {
        TMP_Text label = null!;
        var row = NativeWidgets.BareButton(list, name, onClick, (button, text) =>
        {
            label = text;
            var layout = NativeWidgets.Layout(button);
            layout.minHeight = layout.preferredHeight = Height;
            var group = button.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(FaceLeft, Right, 0, 0);
            group.childAlignment = TextAnchor.MiddleLeft;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = group.childForceExpandHeight = false;
            ButtonStyle.Card.Apply(button);
        });

        PilotPicture.Create(row.transform, faces, who.Face, new Vector2(FaceWidth, Height - 2f * FaceTop + FrameWidth));
        var gap = NativeWidgets.Spacer(row.transform, 0f);
        gap.minWidth = gap.preferredWidth = Spacing;

        var texts = NativeWidgets.Column(row.transform, 0f);
        var width = NativeWidgets.Layout(texts);
        width.preferredWidth = 0f;
        width.flexibleWidth = 1f;
        label.transform.SetParent(texts, false);
        Style(label, NameSize, Color.white, TextAlignmentOptions.Left);
        label.enableAutoSizing = true;
        label.fontSizeMin = SmallestName;
        label.fontSizeMax = NameSize;
        Style(NativeWidgets.Label(texts, line.Text), LineSize, HubRows.ToneColor(line.Tone) ?? NativeWidgets.MutedColor, TextAlignmentOptions.Left);

        foreach (var skill in Skills)
            Cell(row.transform, who.Skills[skill].ToString(CultureInfo.InvariantCulture), LevelSize, Color.white, WidthOf(fee != null), TextAlignmentOptions.Center);
        if (fee is var (amount, covered))
            Cell(row.transform, Formats.Amount(amount), FeeSize, covered ? Color.white : NativeWidgets.RefusalColor, FeeWidth, TextAlignmentOptions.Right);

        var frame = new EdgeFrame(row.transform, FrameColor, FrameWidth);
        return selected =>
        {
            (selected ? ButtonStyle.SelectedCard : ButtonStyle.Card).Apply(row);
            frame.Show(selected ? NativeWidgets.SelectedColor : FrameColor, selected ? SelectedFrameWidth : FrameWidth);
        };
    }

    private static float WidthOf(bool fees) => fees ? NarrowColumnWidth : ColumnWidth;

    private static void Cell(Transform row, string text, float size, Color color, float width, TextAlignmentOptions alignment)
    {
        var cell = NativeWidgets.Label(row, text);
        Style(cell, size, color, alignment);
        var layout = NativeWidgets.Layout(cell);
        layout.minWidth = layout.preferredWidth = width;
    }

    private static void Style(TMP_Text text, float size, Color color, TextAlignmentOptions alignment)
    {
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }
}
