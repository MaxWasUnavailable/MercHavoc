using MercHavoc.Common.Gui;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The button of the mod's IMGUI, the docked mission HUD's. It reports itself to <see cref="SyntheticClicks" />, so the
///     debug channel can press it. A synthetic press is taken on the repaint pass, after layout, and fires once.
/// </summary>
internal static class MenuButton
{
    /// <summary>An invisible button over <paramref name="rect" /> that the caller paints; <paramref name="label" /> names it to the debug channel.</summary>
    public static bool Draw(Rect rect, string label)
    {
        var clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
        if (Event.current.type != EventType.Repaint)
            return clicked;

        return SyntheticClicks.Draw(Time.frameCount, label, GUI.enabled) || clicked;
    }
}
