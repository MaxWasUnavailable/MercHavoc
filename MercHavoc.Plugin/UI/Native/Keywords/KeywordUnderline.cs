using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Keywords;

/// <summary>The dotted line under each line of a row's name that has a keyword, placed again when the name's rect or text changes.</summary>
internal sealed class KeywordUnderline : MonoBehaviour
{
    private const float Thickness = 2f;

    private static Sprite? _dots;

    private readonly List<RectTransform> _lines = [];
    private TMP_Text _name = null!;
    private string? _placedText;
    private Vector2 _placedSize;

    /// <summary>Underlines <paramref name="name" />.</summary>
    public static void Attach(TMP_Text name) => name.gameObject.AddComponent<KeywordUnderline>()._name = name;

    // The row is laid out at the end of the frame it is built in, and grows where its name wraps.
    private void LateUpdate()
    {
        var size = _name.rectTransform.rect.size;
        if (size == _placedSize && _name.text == _placedText)
            return;
        (_placedSize, _placedText) = (size, _name.text);

        _name.ForceMeshUpdate();
        var text = _name.textInfo;
        while (_lines.Count < text.lineCount)
            _lines.Add(NewLine());
        for (var i = 0; i < _lines.Count; i++)
        {
            _lines[i].gameObject.SetActive(i < text.lineCount);
            if (i >= text.lineCount)
                continue;
            var line = text.lineInfo[i];
            _lines[i].sizeDelta = new Vector2(line.lineExtents.max.x - line.lineExtents.min.x, Thickness);
            _lines[i].localPosition = new Vector3(line.lineExtents.min.x, line.descender + Thickness, 0f);
        }
    }

    private RectTransform NewLine()
    {
        var rect = (RectTransform)new GameObject("MercHavoc.KeywordUnderline", typeof(RectTransform)) { layer = gameObject.layer }.transform;
        rect.SetParent(transform, false);
        rect.pivot = new Vector2(0f, 1f);
        var dots = rect.gameObject.AddComponent<Image>();
        dots.sprite = Dots();
        dots.type = Image.Type.Tiled;
        dots.pixelsPerUnitMultiplier = 0.5f;
        dots.color = _name.color;
        dots.raycastTarget = false;
        return rect;
    }

    // Two pixels on, two off.
    private static Sprite Dots()
    {
        if (_dots != null)
            return _dots;
        var texture = new Texture2D(4, 1, TextureFormat.RGBA32, false)
        {
            name = "MercHavoc.Dots", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        texture.SetPixels([Color.white, Color.white, Color.clear, Color.clear]);
        texture.Apply();
        _dots = Sprite.Create(texture, new Rect(0, 0, 4, 1), new Vector2(0.5f, 0.5f), 100f);
        _dots.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return _dots;
    }
}
