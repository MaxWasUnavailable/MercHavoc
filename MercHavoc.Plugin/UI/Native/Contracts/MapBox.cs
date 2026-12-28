using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>A framed box with a text on the strategic map: a copy of a region note (<see cref="LocationNote" />) whose parts fill it.</summary>
[Feature(ContractBoardMap.FeatureName)]
[RequiresMember(typeof(LocationNote), nameof(LocationNote._targetImage))]
[RequiresMember(typeof(LocationNote), nameof(LocationNote._content))]
internal sealed class MapBox
{
    private readonly Image? _background;

    private MapBox(RectTransform rect, RectTransform content, TMP_Text text, Image? background, Image? frame)
    {
        Rect = rect;
        Content = content;
        Text = text;
        _background = background;
        Frame = frame;
        Button = rect.GetComponent<Button>();
    }

    /// <summary>The box.</summary>
    public RectTransform Rect { get; }

    /// <summary>What holds its parts.</summary>
    public RectTransform Content { get; }

    /// <summary>Its text.</summary>
    public TMP_Text Text { get; }

    /// <summary>Its frame, or null.</summary>
    public Image? Frame { get; }

    /// <summary>The colour it is filled with.</summary>
    public Color Fill
    {
        set
        {
            if (_background != null)
                _background.color = value;
        }
    }

    /// <summary>Its button.</summary>
    public Button Button { get; }

    /// <summary>Adds a box copied from <paramref name="note" /> to <paramref name="parent" />, filled with <paramref name="fill" />. Its button is on.</summary>
    public static MapBox Create(LocationNote note, Transform parent, string name, string text, Color fill, Color textColour)
    {
        var (prepared, paths) = NativeClone.Prepare(note.gameObject, "map-box", copy =>
        {
            var original = copy.GetComponent<LocationNote>();
            var frame = original._content.GetComponentsInChildren<Image>().LastOrDefault(i => i.sprite != null && i.sprite.border != Vector4.zero);
            var found = (Content: NativeClone.PathTo(copy.transform, original._content.transform),
                Background: NativeClone.PathTo(copy.transform, original._targetImage), Frame: NativeClone.PathTo(copy.transform, frame));
            NativeClone.Strip(copy);
            return found;
        });
        var gameObject = NativeClone.Stage(prepared, name);
        var content = NativeClone.Follow<RectTransform>(gameObject.transform, paths.Content)!;
        content.gameObject.SetActive(true);
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 0.5f);
        content.offsetMin = content.offsetMax = Vector2.zero;

        var background = NativeClone.Follow<Image>(gameObject.transform, paths.Background);
        if (background != null)
            background.color = fill;
        var label = content.GetComponentInChildren<TMP_Text>(true);
        label.text = text;
        label.color = textColour;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.margin = Vector4.zero;
        label.raycastTarget = false;
        NativeClone.Place(gameObject, parent);
        return new MapBox((RectTransform)gameObject.transform, content, label, background, NativeClone.Follow<Image>(gameObject.transform, paths.Frame));
    }

    /// <summary>Puts the box's centre at <paramref name="position" /> from <paramref name="anchor" /> of its parent.</summary>
    public void Place(Vector2 anchor, Vector2 position, Vector2 size)
    {
        Rect.anchorMin = Rect.anchorMax = anchor;
        Rect.pivot = new Vector2(0.5f, 0.5f);
        Rect.anchoredPosition = position;
        Rect.sizeDelta = size;
    }

    /// <summary>Has the box take neither the pointer nor the focus.</summary>
    public void LetPointerThrough()
    {
        Button.enabled = false;
        foreach (var graphic in Rect.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
    }
}
