using System.Collections.Generic;
using MercHavoc.Common.Gui;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.UI.Native;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     Short lines for the player over the mission HUD, such as a contract force's reinforcement notice: centred under the
///     contract line, on its dark panel, in the menus' accent colour, for a few seconds each. They show only while a
///     contract's mission is played (<see cref="ContractRun.Playing" />) and are dropped once it is left.
/// </summary>
internal sealed class HudNotices : MonoBehaviour
{
    // Seconds a notice stays up.
    private const float ShowSeconds = 8f;

    // The most notices shown at once; the oldest goes first.
    private const int MaxLines = 3;

    // Below the contract line, on the menus' reference screen.
    private const float Top = 64f;
    private const float Padding = 8f;
    private const float Spacing = 6f;

    private static readonly List<(string Text, float Until)> Lines = [];

    internal static void Initialize()
    {
        var host = new GameObject("MercHavoc.HudNotices") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<HudNotices>();
    }

    /// <summary>Shows <paramref name="text" /> over the mission HUD for a few seconds.</summary>
    public static void Show(string text)
    {
        Lines.Add((text, Time.time + ShowSeconds));
        if (Lines.Count > MaxLines)
            Lines.RemoveAt(0);
    }

    /// <summary>Takes <paramref name="text" /> down if it is still shown.</summary>
    public static void Withdraw(string text) => Lines.RemoveAll(l => l.Text == text);

    private void Update()
    {
        if (!ContractRun.Active)
            Lines.Clear();
        else
            Lines.RemoveAll(l => l.Until <= Time.time);
    }

    private void OnGUI()
    {
        if (Lines.Count == 0 || !ContractRun.Playing || ModalScreen.AnyOpen || HudCover.Active)
            return;

        var (style, screenWidth) = MenuStyle.Begin();
        var top = Top;
        foreach (var (text, _) in Lines)
        {
            var content = new GUIContent(text);
            var size = style.HudNotice.CalcSize(content);
            var rect = new Rect((screenWidth - size.x) / 2f - Padding, top, size.x + Padding * 2, size.y + Padding);
            GUI.Box(rect, GUIContent.none, style.Panel);
            GUI.Label(rect, content, style.HudNotice);
            top += rect.height + Spacing;
        }
    }
}
