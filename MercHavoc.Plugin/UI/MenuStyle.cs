using TMPro;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The look of the mod's IMGUI, the docked mission HUD: text in the game's pixel font laid out on a reference screen
///     1080 pixels high and scaled to the real one, and the dark box behind a HUD notice. Styles can only be built inside
///     <c>OnGUI</c>, so <see cref="Begin" /> builds them on first use.
/// </summary>
internal sealed class MenuStyle
{
    /// <summary>The height of the reference screen the HUD is laid out on.</summary>
    public const float ReferenceHeight = 1080f;

    /// <summary>The accent colour of headings and of what is selected.</summary>
    public static readonly Color AccentColor = new(1f, 0.8f, 0.45f);

    /// <summary>Secondary text.</summary>
    public static readonly Color MutedColor = new(0.75f, 0.75f, 0.75f);

    /// <summary>Errors and losses.</summary>
    public static readonly Color ErrorColor = new(1f, 0.45f, 0.4f);

    /// <summary>What can't be pressed or picked.</summary>
    public static readonly Color DisabledColor = new(0.4f, 0.4f, 0.4f);

    private const int NoticeFontSize = 20;
    private const int HudFontSize = 16;
    private const string RegularFontAsset = "8bitOperatorPlus-Regular SDF";
    private const string BoldFontAsset = "8bitOperatorPlus-Bold SDF";

    private static MenuStyle? _shared;

    private MenuStyle()
    {
        var font = GameFont(RegularFontAsset);
        var bold = GameFont(BoldFontAsset);
        if (bold == null)
            bold = font;
        Panel = new GUIStyle { normal = { background = SolidTexture(new Color(0.12f, 0.12f, 0.12f, 1f)) } };
        HudNotice = new GUIStyle(GUI.skin.label)
        {
            font = font, fontSize = NoticeFontSize, alignment = TextAnchor.MiddleCenter, wordWrap = false, normal = { textColor = AccentColor }
        };
        HudText = new GUIStyle(GUI.skin.label)
        {
            font = font, fontSize = HudFontSize, wordWrap = false, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Overflow,
            padding = new RectOffset(), margin = new RectOffset()
        };
        HudValue = new GUIStyle(HudText) { alignment = TextAnchor.MiddleRight };
        HudName = new GUIStyle(HudText) { font = bold, fontSize = HudFontSize + 2 };
        WheelOrder = new GUIStyle(HudText) { font = bold, fontSize = HudFontSize - 1, alignment = TextAnchor.MiddleCenter };
        WheelStance = new GUIStyle(HudText) { fontSize = HudFontSize - 2, alignment = TextAnchor.MiddleCenter };
        HudTitle = new GUIStyle(HudText) { alignment = TextAnchor.MiddleCenter };
        HudButton = new GUIStyle(HudText) { font = bold, alignment = TextAnchor.MiddleCenter };
        HudCaption = new GUIStyle(HudName) { alignment = TextAnchor.MiddleCenter };
        HudClock = new GUIStyle(HudName) { fontSize = HudFontSize + 6 };
    }

    /// <summary>The dark box behind a HUD notice.</summary>
    public GUIStyle Panel { get; }

    /// <summary>A centred notice line over the mission HUD, in the accent colour.</summary>
    public GUIStyle HudNotice { get; }

    /// <summary>A left-aligned line of the docked HUD (squad strip, contract tab), drawn outlined in a colour of the caller's choice.</summary>
    public GUIStyle HudText { get; }

    /// <summary>A right-aligned value of the docked HUD.</summary>
    public GUIStyle HudValue { get; }

    /// <summary>A unit's or contract's name in the docked HUD.</summary>
    public GUIStyle HudName { get; }

    /// <summary>The label of an order on the order wheel.</summary>
    public GUIStyle WheelOrder { get; }

    /// <summary>The label of a stance on the order wheel.</summary>
    public GUIStyle WheelStance { get; }

    /// <summary>The centred title of a section of the tac map's legend.</summary>
    public GUIStyle HudTitle { get; }

    /// <summary>The centred label of a docked HUD button.</summary>
    public GUIStyle HudButton { get; }

    /// <summary>A unit's name centred under a part of the HUD.</summary>
    public GUIStyle HudCaption { get; }

    /// <summary>The contract's time left in the docked HUD.</summary>
    public GUIStyle HudClock { get; }

    /// <summary>
    ///     Scales the GUI to the reference screen and returns the styles with the reference screen's width. Call at the
    ///     start of <c>OnGUI</c>.
    /// </summary>
    public static (MenuStyle Style, float ScreenWidth) Begin()
    {
        var scale = Screen.height / ReferenceHeight;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        _shared ??= new MenuStyle();
        return (_shared, Screen.width / scale);
    }

    // The game's TextMeshPro fonts are dynamic, so each keeps the Unity font it rasterises from, which IMGUI can draw with.
    private static Font? GameFont(string assetName)
    {
        foreach (var asset in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            if (asset.name == assetName && asset.sourceFontFile != null)
                return asset.sourceFontFile;
        MercHavocPlugin.Log.Warn($"The game's font '{assetName}' is not loaded; the mod's HUD draws without it");
        return null;
    }

    private static Texture2D SolidTexture(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}
