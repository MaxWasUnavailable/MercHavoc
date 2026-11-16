using MercHavoc.Common.Gui;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The button of the merc-mode IMGUI menus. It behaves like <c>GUILayout.Button</c> and additionally reports itself
///     to <see cref="SyntheticClicks" />, so the debug channel can press it. A synthetic press is taken on the repaint
///     pass, after layout, and fires once.
/// </summary>
internal static class MenuButton
{
    public static bool Draw(string label, GUIStyle style, params GUILayoutOption[] options)
    {
        var clicked = GUILayout.Button(label, style, options);
        if (Event.current.type != EventType.Repaint)
            return clicked;

        return SyntheticClicks.Draw(Time.frameCount, label, GUI.enabled) || clicked;
    }

    /// <summary>An invisible button over <paramref name="rect" /> that the caller paints; <paramref name="label" /> names it to the debug channel.</summary>
    public static bool Draw(Rect rect, string label)
    {
        var clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        if (Event.current.type != EventType.Repaint)
            return clicked;

        return SyntheticClicks.Draw(Time.frameCount, label, GUI.enabled) || clicked;
    }
}
