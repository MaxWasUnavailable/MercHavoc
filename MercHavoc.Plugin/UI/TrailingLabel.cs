using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     A label on the line of a left-aligned game text, in its font, size, colour and vertical alignment, starting a gap
///     after the text's end. It follows the text's width as the game changes the text, and takes no part in the text's
///     layout.
/// </summary>
internal sealed class TrailingLabel : MonoBehaviour
{
    private TMP_Text _anchor = null!;
    private RectTransform _rect = null!;
    private float _gap;
    private string? _anchorText;

    /// <summary>The label itself.</summary>
    public TextMeshProUGUI Text { get; private set; } = null!;

    /// <summary>
    ///     Finds the label named <paramref name="name" /> after <paramref name="anchor" />, or null if it has none.
    /// </summary>
    public static TrailingLabel? Find(TMP_Text anchor, string name)
    {
        var child = anchor.transform.Find(name);
        if (child == null)
            return null;
        var label = child.GetComponent<TrailingLabel>();
        return label == null ? null : label;
    }

    /// <summary>
    ///     The label named <paramref name="name" /> after <paramref name="anchor" />, added on first use.
    /// </summary>
    public static TrailingLabel Ensure(TMP_Text anchor, string name)
    {
        var existing = Find(anchor, name);
        if (existing != null)
            return existing;

        var host = new GameObject(name, typeof(RectTransform));
        host.transform.SetParent(anchor.transform, false);
        host.AddComponent<LayoutElement>().ignoreLayout = true;
        var rect = (RectTransform)host.transform;
        rect.anchorMin = new Vector2(0, 0);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 0.5f);

        var text = host.AddComponent<TextMeshProUGUI>();
        text.font = anchor.font;
        text.fontSize = anchor.fontSize;
        text.color = anchor.color;
        text.horizontalAlignment = HorizontalAlignmentOptions.Left;
        text.verticalAlignment = anchor.verticalAlignment;
        text.margin = new Vector4(0, anchor.margin.y, 0, anchor.margin.w);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;

        var label = host.AddComponent<TrailingLabel>();
        label._anchor = anchor;
        label._rect = rect;
        label._gap = anchor.fontSize;
        label.Text = text;
        return label;
    }

    /// <summary>Shows <paramref name="text" />, or hides the label for null.</summary>
    public void Show(string? text)
    {
        if (gameObject.activeSelf != (text != null))
            gameObject.SetActive(text != null);
        if (text == null || text == Text.text)
            return;
        Text.text = text;
        Place();
    }

    private void LateUpdate()
    {
        if (_anchor.text != _anchorText)
            Place();
    }

    private void Place()
    {
        _anchorText = _anchor.text;
        _rect.anchoredPosition = new Vector2(_anchor.preferredWidth - _anchor.margin.z + _gap, 0);
        _rect.sizeDelta = new Vector2(Text.preferredWidth, 0);
    }
}
