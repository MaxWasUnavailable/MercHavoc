using TMPro;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The look shared by the merc-mode IMGUI menus: opaque dark panels and 20-pixel text in the game's pixel font, laid out
///     on a reference screen 1080 pixels high and scaled to the real one. Styles can only be built inside <c>OnGUI</c>, so
///     <see cref="Begin" /> builds them on first use.
/// </summary>
internal sealed class MenuStyle
{
    /// <summary>The height of the reference screen the menus are laid out on.</summary>
    public const float ReferenceHeight = 1080f;

    private const int FontSize = 20;
    private const string RegularFontAsset = "8bitOperatorPlus-Regular SDF";
    private const string BoldFontAsset = "8bitOperatorPlus-Bold SDF";
    private static readonly Color ErrorColor = new(1f, 0.45f, 0.4f);
    private static readonly Color MutedColor = new(0.75f, 0.75f, 0.75f);
    private static readonly Color IncomeColor = new(0.55f, 0.9f, 0.55f);
    private static readonly Color AccentColor = new(1f, 0.8f, 0.45f);

    private static MenuStyle? _shared;

    private MenuStyle()
    {
        var font = GameFont(RegularFontAsset);
        var bold = GameFont(BoldFontAsset);
        if (bold == null)
            bold = font;
        Label = new GUIStyle(GUI.skin.label) { font = font, fontSize = FontSize, wordWrap = true };
        Inline = new GUIStyle(GUI.skin.label) { font = font, fontSize = FontSize, wordWrap = false, alignment = TextAnchor.MiddleLeft };
        Button = new GUIStyle(GUI.skin.button) { font = font, fontSize = FontSize };
        Field = new GUIStyle(GUI.skin.textField) { font = font, fontSize = FontSize };
        Title = new GUIStyle(GUI.skin.label) { font = bold, fontSize = FontSize + 8 };
        Heading = new GUIStyle(Label) { font = bold, fontSize = FontSize + 2, normal = { textColor = AccentColor } };
        Error = new GUIStyle(Label) { normal = { textColor = ErrorColor } };
        Note = new GUIStyle(Label) { fontSize = FontSize - 2, normal = { textColor = MutedColor } };
        Income = new GUIStyle(Label) { alignment = TextAnchor.UpperRight, wordWrap = false, normal = { textColor = IncomeColor } };
        Expense = new GUIStyle(Income) { normal = { textColor = ErrorColor } };
        SelectedTab = new GUIStyle(Button) { normal = { background = Button.active.background, textColor = AccentColor } };
        Panel = new GUIStyle { normal = { background = SolidTexture(new Color(0.12f, 0.12f, 0.12f, 1f)) }, padding = new RectOffset(16, 16, 12, 16) };
        Bar = new GUIStyle { normal = { background = SolidTexture(new Color(0.05f, 0.05f, 0.05f, 1f)) }, padding = new RectOffset(8, 8, 4, 4) };
        BarLine = new GUIStyle(Inline)
        {
            fontSize = FontSize - 3, alignment = TextAnchor.MiddleRight, clipping = TextClipping.Clip, padding = new RectOffset(), margin = new RectOffset()
        };
        BarNotice = new GUIStyle(Error) { normal = { background = Bar.normal.background, textColor = ErrorColor }, padding = Bar.padding };
    }

    public GUIStyle Label { get; }

    /// <summary>A single line, vertically centred, as wide as its text.</summary>
    public GUIStyle Inline { get; }

    public GUIStyle Button { get; }
    public GUIStyle Field { get; }
    public GUIStyle Title { get; }

    /// <summary>A section heading inside a panel.</summary>
    public GUIStyle Heading { get; }

    public GUIStyle Error { get; }

    /// <summary>Secondary, muted text.</summary>
    public GUIStyle Note { get; }

    /// <summary>A right-aligned amount received.</summary>
    public GUIStyle Income { get; }

    /// <summary>A right-aligned amount paid.</summary>
    public GUIStyle Expense { get; }

    /// <summary>The button of the selected tab.</summary>
    public GUIStyle SelectedTab { get; }

    /// <summary>The background of a menu panel.</summary>
    public GUIStyle Panel { get; }

    /// <summary>The background of a bar laid over the game's own header.</summary>
    public GUIStyle Bar { get; }

    /// <summary>A smaller right-aligned line of the bar, clipped to its width.</summary>
    public GUIStyle BarLine { get; }

    /// <summary>A wrapping error message on the bar's background.</summary>
    public GUIStyle BarNotice { get; }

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

    /// <summary>A rectangle of <paramref name="width" /> by <paramref name="height" /> centred on the reference screen.</summary>
    public static Rect Centered(float screenWidth, float width, float height) =>
        new((screenWidth - width) / 2, (ReferenceHeight - height) / 2, width, height);

    // The game's TextMeshPro fonts are dynamic, so each keeps the Unity font it rasterises from, which IMGUI can draw with.
    private static Font? GameFont(string assetName)
    {
        foreach (var asset in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            if (asset.name == assetName && asset.sourceFontFile != null)
                return asset.sourceFontFile;
        MercHavocPlugin.Log.Warn($"The game's font '{assetName}' is not loaded; the mod's menus draw without it");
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
