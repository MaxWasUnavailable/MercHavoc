using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.UI.Native.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>The outfit's walker on the strategic map, with the outfit's name under it.</summary>
internal sealed class WalkerMark
{
    // The picture is 74 by 50 pixels, two on the screen for each at 2560x1440.
    private const float Width = 111f;
    private const float Height = 75f;
    private const float NameWidth = 220f;
    private const float NameHeight = 24f;
    private const float NameSize = 17f;
    private const float NamePadding = 6f;

    // How far its feet stand below the point it is at.
    private const float Feet = 12f;

    private static readonly Color Ground = new(0.05f, 0.05f, 0.06f);
    private static Texture2D? _lines;
    private static Texture2D? _mask;

    private readonly RectTransform _root;
    private readonly TMP_Text _name;
    private readonly RectTransform _plate;

    /// <summary>Adds the walker to <paramref name="parent" />, whose bottom-left corner is the map's origin.</summary>
    public WalkerMark(Transform parent)
    {
        _root = new GameObject("MercHavoc.Walker", typeof(RectTransform)).GetComponent<RectTransform>();
        _root.SetParent(parent, false);
        _root.anchorMin = _root.anchorMax = Vector2.zero;
        _root.pivot = new Vector2(0.5f, 0f);
        _root.sizeDelta = new Vector2(Width, Height);
        if (_lines == null)
            _lines = BaseArt.Load("on-map");
        if (_mask == null)
            _mask = BaseArt.Load("on-map-mask");
        Picture(_mask, Ground);
        Picture(_lines, Color.white);

        _plate = NativeWidgets.Fill(_root, "MercHavoc.Plate", Ground);
        _plate.anchorMin = _plate.anchorMax = new Vector2(0.5f, 0f);
        _plate.pivot = new Vector2(0.5f, 1f);
        _plate.anchoredPosition = Vector2.zero;
        _name = NativeWidgets.Label(_root, "", NativeWidgets.SelectedColor);
        _name.fontSize = NameSize;
        // An outfit's name as typed.
        _name.richText = false;
        _name.alignment = TextAlignmentOptions.Center;
        _name.textWrappingMode = TextWrappingModes.NoWrap;
        _name.overflowMode = TextOverflowModes.Ellipsis;
        _name.raycastTarget = false;
        var rect = _name.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(NameWidth, NameHeight);
    }

    /// <summary>What it covers with its name, in map units.</summary>
    public MapArea Box
    {
        get
        {
            var at = _root.anchoredPosition;
            var half = Mathf.Max(Width, _plate.sizeDelta.x) / 2f;
            return new MapArea(new MapPoint(at.x - half, at.y - NameHeight), new MapPoint(at.x + half, at.y + Height));
        }
    }

    /// <summary>The outfit's name.</summary>
    public string Name
    {
        set
        {
            _name.text = value;
            _plate.sizeDelta = new Vector2(Mathf.Min(_name.preferredWidth + 2f * NamePadding, NameWidth), NameHeight);
        }
    }

    /// <summary>Puts it at <paramref name="point" />.</summary>
    public void Place(MapPoint point) => _root.anchoredPosition = new Vector2((float)point.X, (float)point.Y - Feet);

    private void Picture(Texture2D? texture, Color colour)
    {
        if (texture == null)
            return;
        var image = new GameObject("MercHavoc.Picture", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<RawImage>();
        image.texture = texture;
        image.color = colour;
        image.raycastTarget = false;
        var rect = image.rectTransform;
        rect.SetParent(_root, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
