using System.Collections.Generic;
using MercHavoc.Core.Items;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Keywords;

/// <summary>
///     The tooltips of a card's rule keywords, one under another, hanging under the card, or over it where there is no room
///     below, for a card the pointer can't reach (a hover card, the vehicle builder's item panel). It is left out of the
///     card's layout.
/// </summary>
internal sealed class KeywordStack : MonoBehaviour
{
    private const string ObjectName = "MercHavoc.KeywordStack";
    private const float Gap = 4f;

    private RectTransform Rect => (RectTransform)transform;

    /// <summary>Shows <paramref name="keywords" />' tooltips under <paramref name="card" />, replacing any it shows; none removes them.</summary>
    public static void Show(RectTransform card, IReadOnlyList<KeywordText> keywords)
    {
        var old = card.Find(ObjectName);
        if (old != null)
            DestroyImmediate(old.gameObject);
        if (keywords.Count == 0)
            return;

        var rect = (RectTransform)new GameObject(ObjectName, typeof(RectTransform)) { layer = card.gameObject.layer }.transform;
        rect.SetParent(card, false);
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        NativeWidgets.Layout(rect).ignoreLayout = true;
        var column = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        column.spacing = Gap;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = column.childForceExpandHeight = false;
        var fitter = rect.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        foreach (var keyword in keywords)
        {
            // The column sizes its tooltips; their own fitter would resize them about their pivot, off the column's edge.
            var tooltip = KeywordTooltip.Create(rect, keyword);
            var own = tooltip == null ? null : tooltip.GetComponent<ContentSizeFitter>();
            if (own != null)
                own.enabled = false;
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        rect.gameObject.AddComponent<KeywordStack>().LateUpdate();
    }

    // The card moves with the pointer and grows as its rows are laid out.
    private void LateUpdate()
    {
        var card = (RectTransform)transform.parent;
        var canvas = card.GetComponentInParent<Canvas>();
        if (canvas == null)
            return;
        var root = (RectTransform)canvas.rootCanvas.transform;
        var corners = new Vector3[4];
        card.GetWorldCorners(corners);
        var bottom = root.InverseTransformPoint(corners[0]).y;
        var below = bottom - Gap - Rect.rect.height >= root.rect.yMin;
        Rect.pivot = below ? Vector2.up : Vector2.zero;
        Rect.anchorMin = Rect.anchorMax = below ? Vector2.zero : Vector2.up;
        Rect.anchoredPosition = new Vector2(0f, below ? -Gap : Gap);
    }
}
