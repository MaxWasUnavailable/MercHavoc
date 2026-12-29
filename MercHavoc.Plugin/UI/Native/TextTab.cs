using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     A tab for a view inside a page: its name alone, muted, over an amber underline and in white when selected. Put a
///     page's tabs in a <see cref="NativeWidgets.Row" /> that doesn't expand; each is as wide as its name.
/// </summary>
internal static class TextTab
{
    private const string UnderlineName = "MercHavoc.Underline";
    private const float FontSize = 20f;
    private const int Padding = 10;
    private const float UnderlineHeight = 3f;

    /// <summary>Adds the tab <paramref name="label" /> to <paramref name="parent" />; pressing it runs <paramref name="onClick" />.</summary>
    public static Button Create(Transform parent, string label, Action onClick, bool selected) =>
        NativeWidgets.BareButton(parent, label, onClick, (button, text) =>
        {
            Bare(button, text);
            var underline = NativeWidgets.Fill(button.transform, UnderlineName, NativeWidgets.SelectedColor);
            NativeWidgets.Layout(underline).ignoreLayout = true;
            underline.anchorMax = new Vector2(1f, 0f);
            underline.sizeDelta = new Vector2(0f, UnderlineHeight);
            underline.pivot = new Vector2(0.5f, 0f);
            Mark(button, selected);
        });

    /// <summary>A button of its name alone, in the look of a tab that isn't selected, for an action far less common than the page's others.</summary>
    public static Button Action(Transform parent, string label, Action onClick) =>
        NativeWidgets.BareButton(parent, label, onClick, (button, text) =>
        {
            Bare(button, text);
            ButtonStyle.Tab.Apply(button);
        });

    // The button without its fill, as wide as its text, which takes its tints.
    private static void Bare(Button button, TMP_Text text)
    {
        text.fontSize = FontSize;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        button.targetGraphic.color = Color.clear;
        button.targetGraphic = text;
        var group = button.gameObject.AddComponent<HorizontalLayoutGroup>();
        group.padding = new RectOffset(Padding, Padding, 0, 0);
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = group.childForceExpandHeight = false;
        group.childAlignment = TextAnchor.MiddleCenter;
    }

    /// <summary>Shows <paramref name="tab" /> as the selected one or not.</summary>
    public static void Mark(Button tab, bool selected)
    {
        tab.transform.Find(UnderlineName).gameObject.SetActive(selected);
        (selected ? ButtonStyle.SelectedTab : ButtonStyle.Tab).Apply(tab);
    }
}
