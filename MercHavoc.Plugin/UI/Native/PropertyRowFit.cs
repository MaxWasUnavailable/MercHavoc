using System.Linq;
using MercHavoc.Common.Requirements;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Grows a stat card row (<see cref="ItemPropertyCardHandler" />) to fit its wrapped name or value: the row is its
///     single-line height plus the most either text gains by wrapping, and each text keeps the top of its single-line
///     place and grows downwards, so a wrapped value's first line stays level with the name and a single-line row keeps
///     the game's height and look. It replaces the handler's own growth, which adds whole rows from a measure that leaves
///     a wrapped second line cut off or over the next row.
/// </summary>
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._nameText))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._valueText))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._rectTransform))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._startHeight))]
internal sealed class PropertyRowFit : MonoBehaviour, ILayoutElement, ILayoutGroup
{
    // Above the row's LayoutElement, which holds its single-line height.
    private const int Priority = 2;

    // Less than this is rounding, not a wrapped line.
    private const float MinGrowth = 0.5f;

    // A width no row text reaches, to measure a text on its unwrapped lines.
    private const float Unbounded = 32767f;

    private RowText[] _texts = [];
    private float _height;
    private bool _sizesItself;
    private DrivenRectTransformTracker _tracker;

    /// <summary>
    ///     Makes <paramref name="row" />, the part of a stat card row laid out by its container, fit the texts of its
    ///     <paramref name="card" /> from now on.
    /// </summary>
    public static void Attach(RectTransform row, ItemPropertyCardHandler card)
    {
        if (row.GetComponent<PropertyRowFit>() != null)
            return;

        var fit = row.gameObject.AddComponent<PropertyRowFit>();
        fit._height = card._startHeight;
        // A list that keeps its rows' own heights, as the mission information list does, leaves the row to size itself.
        var group = row.parent == null ? null : row.parent.GetComponent<HorizontalOrVerticalLayoutGroup>();
        fit._sizesItself = group == null || !group.childControlHeight;
        fit._texts = new TMP_Text?[] { card._nameText, card._valueText }
            .Where(text => text != null && text.transform.IsChildOf(row))
            .Select(text => new RowText(text!, row, card._startHeight))
            .ToArray();
        // Without its rect the handler stops resizing the row each frame.
        card._rectTransform = null;
        LayoutRebuilder.MarkLayoutForRebuild(row);
    }

    public float minWidth => -1f;
    public float preferredWidth => -1f;
    public float flexibleWidth => -1f;
    public float minHeight => preferredHeight;
    public float preferredHeight { get; private set; }
    public float flexibleHeight => -1f;
    public int layoutPriority => Priority;

    public void CalculateLayoutInputHorizontal()
    {
    }

    public void CalculateLayoutInputVertical()
    {
        var growth = 0f;
        foreach (var text in _texts)
            growth = Mathf.Max(growth, text.Measure());
        preferredHeight = _height + growth;
        // Sized here rather than when the row is laid out, so its list counts the new height in its own calculation.
        if (_sizesItself)
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, preferredHeight);
    }

    public void SetLayoutHorizontal()
    {
    }

    public void SetLayoutVertical()
    {
        _tracker.Clear();
        foreach (var text in _texts)
            text.Place(this, ref _tracker);
    }

    private void OnDisable() => _tracker.Clear();

    // A row text: its single-line place, as the distance of its top below its parent's top and its height, and what it
    // gains by wrapping at its current width.
    private sealed class RowText
    {
        private readonly TMP_Text _text;
        private readonly float _top;
        private readonly float _height;
        private string? _measured;
        private float _measuredSize;
        private float _lineHeight;
        private float _growth;

        public RowText(TMP_Text text, RectTransform row, float rowHeight)
        {
            _text = text;
            var rect = text.rectTransform;
            var parentHeight = HeightAt((RectTransform)rect.parent, row, rowHeight);
            _top = parentHeight - (rect.anchorMax.y * parentHeight + rect.offsetMax.y);
            _height = HeightAt(rect, row, rowHeight);
        }

        public float Measure()
        {
            if (string.IsNullOrEmpty(_text.text) || !_text.gameObject.activeInHierarchy)
                return _growth = 0f;
            // Its height without wrapping, measured again only when the text or its size changes.
            if (!ReferenceEquals(_measured, _text.text) || !Mathf.Approximately(_measuredSize, _text.fontSize))
            {
                _lineHeight = _text.GetPreferredValues(Unbounded, Unbounded).y;
                _measured = _text.text;
                _measuredSize = _text.fontSize;
            }

            var growth = _text.preferredHeight - _lineHeight;
            return _growth = growth > MinGrowth ? growth : 0f;
        }

        // Anchored to its parent's top at its single-line place, taller by its growth.
        public void Place(Object driver, ref DrivenRectTransformTracker tracker)
        {
            var rect = _text.rectTransform;
            tracker.Add(driver, rect, DrivenTransformProperties.AnchorMinY | DrivenTransformProperties.AnchorMaxY |
                                      DrivenTransformProperties.AnchoredPositionY | DrivenTransformProperties.SizeDeltaY);
            var height = _height + _growth;
            rect.anchorMin = new Vector2(rect.anchorMin.x, 1f);
            rect.anchorMax = new Vector2(rect.anchorMax.x, 1f);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -_top - (1f - rect.pivot.y) * height);
        }

        // The height of a part of the row while the row is rowHeight tall.
        private static float HeightAt(RectTransform rect, RectTransform row, float rowHeight)
        {
            if (rect == row)
                return rowHeight;
            var parentHeight = HeightAt((RectTransform)rect.parent, row, rowHeight);
            return (rect.anchorMax.y - rect.anchorMin.y) * parentHeight + rect.offsetMax.y - rect.offsetMin.y;
        }
    }
}
