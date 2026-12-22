using System;
using System.Collections.Generic;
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
    private const float AccentWidth = 5f;
    private const float NameSize = 24f;
    private const float StatusSize = 16f;
    private const float RuleWidth = 2f;

    /// <summary>
    ///     Adds the list and a rule at its right to the row <paramref name="parent" />: an entry per page of
    ///     <paramref name="pages" />, the one at <paramref name="selected" /> marked; pressing one runs
    ///     <paramref name="select" /> with its index.
    /// </summary>
    public static RectTransform Build(Transform parent, IReadOnlyList<(string Name, StatusLine? Status)> pages, int selected, Action<int> select)
    {
        var list = NativeWidgets.Column(parent, 4f);
        list.name = "MercHavoc.SideList";
        var layout = NativeWidgets.Layout(list);
        layout.minWidth = layout.preferredWidth = Width;
        layout.flexibleWidth = 0f;
        for (var i = 0; i < pages.Count; i++)
        {
            var index = i;
            Entry(list, pages[i].Name, pages[i].Status, i == selected, () => select(index));
        }

        var ruleLayout = NativeWidgets.Layout(NativeWidgets.Fill(parent, "MercHavoc.Rule", NativeWidgets.RuleColor));
        ruleLayout.minWidth = ruleLayout.preferredWidth = RuleWidth;
        ruleLayout.flexibleHeight = 1f;
        return list;
    }

    private static void Entry(Transform list, string name, StatusLine? status, bool selected, Action onClick)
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
            (selected ? ButtonStyle.SelectedEntry : ButtonStyle.Entry).Apply(button);
        });
        if (status != null)
            Line(NativeWidgets.Label(entry.transform, status.Text), StatusSize, HubRows.ToneColor(status.Tone) ?? NativeWidgets.MutedColor);
        if (!selected)
            return;

        var accent = NativeWidgets.Fill(entry.transform, "MercHavoc.Accent", NativeWidgets.SelectedColor);
        NativeWidgets.Layout(accent).ignoreLayout = true;
        accent.anchorMax = new Vector2(0f, 1f);
        accent.sizeDelta = new Vector2(AccentWidth, 0f);
        accent.pivot = new Vector2(0f, 0.5f);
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
