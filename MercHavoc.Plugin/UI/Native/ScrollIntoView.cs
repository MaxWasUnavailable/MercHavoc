using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     On a widget of a scroll list: moves the list as far as it takes to show the whole widget, once it is laid out, and is
///     then gone. A widget in view leaves the list where it is.
/// </summary>
internal sealed class ScrollIntoView : MonoBehaviour
{
    /// <summary>Has the scroll list <paramref name="widget" /> is in show it.</summary>
    public static void Show(Component widget)
    {
        if (widget.GetComponent<ScrollIntoView>() == null)
            widget.gameObject.AddComponent<ScrollIntoView>();
    }

    private void LateUpdate()
    {
        Destroy(this);
        var scroll = GetComponentInParent<ScrollRect>();
        if (scroll == null)
            return;
        Canvas.ForceUpdateCanvases();
        var content = scroll.content;
        var row = RectTransformUtility.CalculateRelativeRectTransformBounds(content, transform);
        var top = content.rect.yMax - row.max.y;
        var bottom = content.rect.yMax - row.min.y;
        var position = content.anchoredPosition;
        position.y = Mathf.Max(0f, Mathf.Clamp(position.y, bottom - scroll.viewport.rect.height, top));
        content.anchoredPosition = position;
    }
}
