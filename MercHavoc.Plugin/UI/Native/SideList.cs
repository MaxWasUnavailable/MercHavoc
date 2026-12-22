using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.UI.Native.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     A tab's list of pages down its left side: each page's name over its status line, without a fill of its own; the
///     selected one has an amber bar on its left edge and a lighter background.
/// </summary>
internal static class SideList
{
    private const float Width = 240f;
    private const float EntryHeight = 64f;
    private const float NameSize = 24f;
    private const float StatusSize = 16f;
    private const float RuleWidth = 2f;

    /// <summary>
    ///     Adds the list and a rule at its right to the row <paramref name="parent" />: an entry per page of
    ///     <paramref name="pages" />, the one at <paramref name="selected" /> marked; pressing one runs
    ///     <paramref name="select" /> with its index. Returns what moves the mark.
    /// </summary>
    public static SelectionMarks<int> Build(Transform parent, IReadOnlyList<(string Name, StatusLine? Status)> pages, int selected, Action<int> select)
    {
        var list = NativeWidgets.Column(parent, 4f);
        list.name = "MercHavoc.SideList";
        var layout = NativeWidgets.Layout(list);
        layout.minWidth = layout.preferredWidth = Width;
        layout.flexibleWidth = 0f;
        var entries = pages.Select((page, index) => Entry(list, page.Name, page.Status, index == selected, () => select(index))).ToList();

        var ruleLayout = NativeWidgets.Layout(NativeWidgets.Fill(parent, "MercHavoc.Rule", NativeWidgets.RuleColor));
        ruleLayout.minWidth = ruleLayout.preferredWidth = RuleWidth;
        ruleLayout.flexibleHeight = 1f;
        return new SelectionMarks<int>(selected, (index, marked) => NativeWidgets.MarkEntry(entries[index], marked));
    }

    private static Button Entry(Transform list, string name, StatusLine? status, bool selected, Action onClick)
    {
        var entry = NativeWidgets.BareButton(list, name, onClick, (button, text) =>
        {
            Line(text, NameSize, Color.white);
            var group = button.gameObject.AddComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(16, 8, 0, 0);
            group.childAlignment = TextAnchor.MiddleLeft;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandHeight = false;
            var layout = NativeWidgets.Layout(button);
            layout.minHeight = layout.preferredHeight = EntryHeight;
            NativeWidgets.MarkEntry(button, selected);
        });
        if (status != null)
            Line(NativeWidgets.Label(entry.transform, status.Text), StatusSize, HubRows.ToneColor(status.Tone) ?? NativeWidgets.MutedColor);
        return entry;
    }

    private static void Line(TMP_Text text, float size, Color color)
    {
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Left;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }
}
