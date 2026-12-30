using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gui;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.UI.Native;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     Short lines for the player over the mission HUD, such as a contract force's reinforcement notice: centred under the
///     contract line and clear of the game's warning banners (<see cref="WarningBanners" />), on its dark panel, in the
///     menus' accent colour, each for a few seconds or held until it is withdrawn (<see cref="HudNoticeLines" />). They
///     show only while a contract's mission is played (<see cref="ContractRun.Playing" />) and are dropped once it is left
///     and as the next contract's mission is launched. They don't show while the order wheel is open, which they would cover.
/// </summary>
internal sealed class HudNotices : MonoBehaviour
{
    // Below the contract line, on the menus' reference screen.
    private const float Top = 64f;
    private const float Padding = 8f;
    private const float Spacing = 6f;

    private static readonly HudNoticeLines Lines = new();
    private static readonly GUIContent Content = new();

    private static ScreenBox? _drawn;

    private readonly WarningBanners _banners = new();

    internal static void Initialize()
    {
        var host = new GameObject("MercHavoc.HudNotices") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<HudNotices>();
        DebugState.Register("hud-notices", Status);
    }

    private static string Status() =>
        Lines.Lines.Count == 0
            ? "none"
            : string.Join("; ", Lines.Lines.Select(l => l.Until == null ? $"{l.Text} (held)" : $"{l.Text} (until {l.Until:0.0}, now {Time.time:0.0})")) +
              (_drawn is { } box ? $"; drawn at {box.X:0},{box.Y:0} {box.Width:0}x{box.Height:0}" : "");

    /// <summary>Shows <paramref name="text" /> over the mission HUD for a few seconds.</summary>
    public static void Show(string text) => Lines.Show(text, Time.time);

    /// <summary>Shows <paramref name="text" /> over the mission HUD until it is withdrawn.</summary>
    public static void Hold(string text) => Lines.Hold(text);

    /// <summary>Takes <paramref name="text" /> down if it is still shown.</summary>
    public static void Withdraw(string text) => Lines.Withdraw(text);

    /// <summary>Takes every line down.</summary>
    public static void Clear() => Lines.Clear();

    private void Update()
    {
        if (!ContractRun.Active)
            Lines.Clear();
        else
            Lines.Expire(Time.time);
    }

    private void OnGUI()
    {
        var lines = Lines.Lines;
        if (lines.Count == 0 || !ContractRun.Playing || ModalScreen.AnyOpen || HudCover.Active || OrderWheel.IsOpen || Event.current.type != EventType.Repaint)
            return;

        var (style, screenWidth) = MenuStyle.Begin();
        float width = 0f, height = -Spacing;
        for (var i = 0; i < lines.Count; i++)
        {
            Content.text = lines[i].Text;
            var size = style.HudNotice.CalcSize(Content);
            width = Mathf.Max(width, size.x + Padding * 2);
            height += size.y + Padding + Spacing;
        }

        var stack = new ScreenBox((screenWidth - width) / 2f, Top, width, height).Below(_banners.Read(), Spacing);
        _drawn = stack;
        var top = (float)stack.Y;
        for (var i = 0; i < lines.Count; i++)
        {
            Content.text = lines[i].Text;
            var size = style.HudNotice.CalcSize(Content);
            var rect = new Rect((screenWidth - size.x) / 2f - Padding, top, size.x + Padding * 2, size.y + Padding);
            GUI.Box(rect, GUIContent.none, style.Panel);
            GUI.Label(rect, Content, style.HudNotice);
            top += rect.height + Spacing;
        }
    }
}
