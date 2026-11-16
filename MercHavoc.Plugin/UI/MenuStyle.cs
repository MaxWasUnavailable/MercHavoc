using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The look shared by the merc-mode IMGUI menus: opaque dark panels and 20-pixel text, laid out on a reference screen
///     1080 pixels high and scaled to the real one. Styles can only be built inside <c>OnGUI</c>, so
///     <see cref="Begin" /> builds them on first use.
/// </summary>
internal sealed class MenuStyle
{
    /// <summary>The height of the reference screen the menus are laid out on.</summary>
    public const float ReferenceHeight = 1080f;

    private const int FontSize = 20;
    private static readonly Color ErrorColor = new(1f, 0.45f, 0.4f);
    private static readonly Color MutedColor = new(0.75f, 0.75f, 0.75f);
    private static readonly Color IncomeColor = new(0.55f, 0.9f, 0.55f);
    private static readonly Color AccentColor = new(1f, 0.8f, 0.45f);

    private static MenuStyle? _shared;

    private MenuStyle()
    {
        Label = new GUIStyle(GUI.skin.label) { fontSize = FontSize, wordWrap = true };
        Inline = new GUIStyle(GUI.skin.label) { fontSize = FontSize, wordWrap = false, alignment = TextAnchor.MiddleLeft };
        Button = new GUIStyle(GUI.skin.button) { fontSize = FontSize };
        Field = new GUIStyle(GUI.skin.textField) { fontSize = FontSize };
        Title = new GUIStyle(GUI.skin.label) { fontSize = FontSize + 8 };
        Heading = new GUIStyle(Label) { fontSize = FontSize + 2, normal = { textColor = AccentColor } };
        Error = new GUIStyle(Label) { normal = { textColor = ErrorColor } };
        Note = new GUIStyle(Label) { fontSize = FontSize - 2, normal = { textColor = MutedColor } };
        Income = new GUIStyle(Label) { alignment = TextAnchor.UpperRight, wordWrap = false, normal = { textColor = IncomeColor } };
        Expense = new GUIStyle(Income) { normal = { textColor = ErrorColor } };
        SelectedTab = new GUIStyle(Button) { normal = { background = Button.active.background, textColor = AccentColor } };
        Panel = new GUIStyle { normal = { background = SolidTexture(new Color(0.12f, 0.12f, 0.12f, 1f)) }, padding = new RectOffset(16, 16, 12, 16) };
        Bar = new GUIStyle { normal = { background = SolidTexture(new Color(0.05f, 0.05f, 0.05f, 1f)) }, padding = new RectOffset(8, 8, 4, 4) };
        BarNote = new GUIStyle(Label) { alignment = TextAnchor.MiddleRight, wordWrap = false, normal = { background = Bar.normal.background }, padding = Bar.padding };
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

    /// <summary>A single right-aligned line on the bar's background, as wide as its text.</summary>
    public GUIStyle BarNote { get; }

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

    private static Texture2D SolidTexture(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}
