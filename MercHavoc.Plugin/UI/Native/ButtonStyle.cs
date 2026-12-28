using MercHavoc.Common.Requirements;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     How a button's target graphic is tinted at rest, under the pointer, with the keyboard's focus and while pressed. The
///     tint eases from one to the next as the game's own buttons do (<see cref="Selectable" />, on unscaled time), so a
///     button that isn't changing costs nothing. The sounds stay those of the game part the button was copied from.
/// </summary>
[Feature(MenuTabs.FeatureName)]
[RequiresMember(typeof(ButtonDataSetter), nameof(ButtonDataSetter._buttonData))]
internal sealed class ButtonStyle
{
    private const float FadeSeconds = 0.1f;

    /// <summary>A solid button, for actions: dimmed at rest, lit under the pointer.</summary>
    public static readonly ButtonStyle Action = new("Action", Grey(0.8f), Color.white, Grey(0.6f));

    /// <summary>The faint fill of a button for an action beside the main ones.</summary>
    public static readonly ButtonStyle Secondary = new("Secondary", White(0.1f), White(0.25f), White(0.15f), true);

    /// <summary>The text of a view tab that isn't selected.</summary>
    public static readonly ButtonStyle Tab = new("Tab", Grey(0.6f), Color.white, Grey(0.8f));

    /// <summary>The text of the selected view tab.</summary>
    public static readonly ButtonStyle SelectedTab = new("SelectedTab", Color.white, Color.white, Color.white);

    /// <summary>The background of a list entry that isn't selected.</summary>
    public static readonly ButtonStyle Entry = new("Entry", White(0f), White(0.1f), White(0.2f), true);

    /// <summary>The background of a selected list entry.</summary>
    public static readonly ButtonStyle SelectedEntry = new("SelectedEntry", White(0.15f), White(0.2f), White(0.2f), true);

    /// <summary>
    ///     The fill of a picture's shape that can be pressed and isn't selected: lit far more than a list entry's, as its
    ///     own drawing covers much of it.
    /// </summary>
    public static readonly ButtonStyle Shape = new("Shape", White(0f), White(0.3f), White(0.4f), true);

    /// <summary>The fill of a framed row that isn't selected.</summary>
    public static readonly ButtonStyle Card = new("Card", White(0.06f), White(0.12f), White(0.2f), true);

    /// <summary>The fill of the selected framed row, a faint amber.</summary>
    public static readonly ButtonStyle SelectedCard = new("SelectedCard", Amber(0.2f), Amber(0.25f), Amber(0.25f), true);

    /// <summary>The brown fill of an offer that isn't selected.</summary>
    public static readonly ButtonStyle Offer = new("Offer", new Color(0.29f, 0.157f, 0.067f), new Color(0.45f, 0.25f, 0.1f), new Color(0.6f, 0.36f, 0.12f), true);

    /// <summary>The fill of the selected offer.</summary>
    public static readonly ButtonStyle SelectedOffer = new("SelectedOffer", Amber(1f), new Color(1f, 0.75f, 0.33f), Amber(1f), true);

    private readonly string _name;
    private readonly Color _rest;
    private readonly Color _lit;
    private readonly Color _pressed;
    // Its fill keeps its rest colour while the button is off, as under a modal screen, rather than the game's solid grey.
    private readonly bool _seeThrough;
    private ButtonData? _data;

    private ButtonStyle(string name, Color rest, Color lit, Color pressed, bool seeThrough = false)
    {
        _name = name;
        _rest = rest;
        _lit = lit;
        _pressed = pressed;
        _seeThrough = seeThrough;
    }

    /// <summary>The tint at rest.</summary>
    public Color Rest => _rest;

    /// <summary>The tint under the pointer and with the keyboard's focus.</summary>
    public Color Lit => _lit;

    /// <summary>Gives <paramref name="button" /> this style: at once while it is inactive, else easing into it.</summary>
    public void Apply(Button button)
    {
        var colors = button.colors;
        colors.normalColor = _rest;
        colors.highlightedColor = colors.selectedColor = _lit;
        colors.pressedColor = _pressed;
        if (_seeThrough)
            colors.disabledColor = _rest;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = FadeSeconds;
        // The setter gives its button the colours of its data as it starts.
        var setter = button.GetComponent<ButtonDataSetter>();
        if (setter != null && setter._buttonData != null)
            setter._buttonData = Data(setter._buttonData, colors);
        button.colors = colors;
    }

    // The part's button data with the style's colours; made once, as every part a style is used on has the same sounds.
    private ButtonData Data(ButtonData original, ColorBlock colors)
    {
        if (_data != null)
            return _data;
        _data = Object.Instantiate(original);
        _data.name = $"MercHavoc.{_name}";
        _data.hideFlags = HideFlags.HideAndDontSave;
        _data.ColorBlock = colors;
        return _data;
    }

    private static Color Grey(float value) => new(value, value, value);

    private static Color White(float alpha) => new(1f, 1f, 1f, alpha);

    private static Color Amber(float alpha) => new(NativeWidgets.SelectedColor.r, NativeWidgets.SelectedColor.g, NativeWidgets.SelectedColor.b, alpha);
}
