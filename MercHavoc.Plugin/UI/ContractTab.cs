using MercHavoc.Common.Gui;
using MercHavoc.Core.Contracts;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Hud;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The running contract on the mission HUD: a translucent tab hanging from the middle of the top edge, wider at the
///     top, with the contract's name and its time left (<see cref="ContractClock" />), amber when low and flashing red
///     when critical, or how the mission ended once it has. Call from <c>OnGUI</c>.
/// </summary>
internal static class ContractTab
{
    private const float Height = 44f;
    private const float Slant = 26f;
    private const float Padding = 18f;
    private const float Spacing = 18f;
    private const float EdgeWidth = 2f;
    private const float FlashSeconds = 0.5f;
    private static readonly Color Fill = new(0f, 0f, 0f, 0.55f);
    private static readonly Color Edge = new(1f, 1f, 1f, 0.9f);

    private static Rect _drawn;
    private static int _drawnFrame = -2;

    /// <summary>The tab's area on the reference screen while it is drawn (this frame or the last), else null.</summary>
    public static ScreenBox? Shown => Time.frameCount - _drawnFrame <= 1 ? new ScreenBox(_drawn.x, _drawn.y, _drawn.width, _drawn.height) : null;

    /// <summary>The tab of contract <paramref name="name" /> with <paramref name="clock" /> left, or <paramref name="ending" /> once the mission ended.</summary>
    public static void Draw(string name, ClockReading? clock, string? ending)
    {
        var (style, screenWidth) = MenuStyle.Begin();
        if (Event.current.type != EventType.Repaint)
            return;

        var nameContent = new GUIContent(name);
        var nameWidth = style.HudName.CalcSize(nameContent).x;
        var (side, sideStyle, sideColor) = ending != null
            ? (ending, style.HudName, MenuStyle.AccentColor)
            : clock != null
                ? (clock.Text, style.HudClock, ClockColor(clock.Urgency))
                : ((string?)null, style.HudName, Color.white);
        var sideWidth = side == null ? 0f : sideStyle.CalcSize(new GUIContent(side)).x;
        var contentWidth = nameWidth + (side == null ? 0f : Spacing + sideWidth);

        var width = contentWidth + 2 * (Slant + Padding);
        var tab = new Rect((screenWidth - width) / 2, 0f, width, Height);
        HudPaint.Tab(tab, Slant, Fill, Edge, EdgeWidth);
        _drawn = tab;
        _drawnFrame = Time.frameCount;

        var body = new Rect(tab.x + Slant + Padding, tab.y, contentWidth, Height - EdgeWidth);
        HudPaint.Text(new Rect(body.x, body.y, nameWidth, body.height), name, style.HudName, Color.white);
        if (side != null)
            HudPaint.Text(new Rect(body.xMax - sideWidth, body.y, sideWidth, body.height), side, sideStyle, sideColor);
    }

    private static Color ClockColor(TimeUrgency urgency) => urgency switch
    {
        TimeUrgency.Critical => Mathf.Repeat(Time.unscaledTime, 2 * FlashSeconds) < FlashSeconds ? SectionHud.ColorOf(DamageShade.Critical) : Color.white,
        TimeUrgency.Low => SectionHud.ColorOf(DamageShade.Damaged),
        _ => Color.white
    };
}
