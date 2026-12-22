using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Common.Gui;

/// <summary>
///     Finishes the layout of a vertical scroll view within the frame. By itself a <see cref="ScrollRect" /> decides whether
///     its content needs the bar before its own height is set, and shows or hides the bar only in its next update, so its
///     first frame can have a bar that isn't needed and a viewport narrowed for it. This lays it out again once its height
///     is set, switches the bar at the same time and keeps the content within the scroll range, also when only the content
///     changes height.
/// </summary>
public sealed class ScrollListFit : MonoBehaviour, ILayoutController, ICanvasElement
{
    // The scroll view's own tolerance for content taller than its viewport.
    private const float Tolerance = 0.01f;

    private ScrollRect _scroll = null!;
    private float _measuredHeight;

    /// <summary>Fits <paramref name="scroll" />, which has its viewport and content, and copies made of it.</summary>
    public static void Attach(ScrollRect scroll)
    {
        scroll.gameObject.AddComponent<ScrollListFit>();
        scroll.content.gameObject.AddComponent<ContentHeight>();
    }

    // How far the content reaches past the viewport.
    private float Overflow => _scroll.content.rect.height - _scroll.viewport.rect.height;

    private bool NeedsBar => Overflow > Tolerance;

    private bool BarFits => _scroll.verticalScrollbar == null || IsShown(_scroll.verticalScrollbar) == NeedsBar;

    public void SetLayoutHorizontal() => _measuredHeight = _scroll.viewport.rect.height;

    public void SetLayoutVertical()
    {
        if (!Mathf.Approximately(_measuredHeight, _scroll.viewport.rect.height))
        {
            _scroll.SetLayoutHorizontal();
            _scroll.SetLayoutVertical();
        }

        if (!BarFits)
            Show(_scroll.verticalScrollbar, NeedsBar);
    }

    public void Rebuild(CanvasUpdate executing)
    {
        if (executing != CanvasUpdate.PostLayout)
            return;
        var position = _scroll.content.anchoredPosition;
        position.y = Mathf.Clamp(position.y, 0f, Mathf.Max(0f, Overflow));
        _scroll.content.anchoredPosition = position;
        // Sizes and places the bar's handle.
        _scroll.Rebuild(CanvasUpdate.PostLayout);
    }

    public void LayoutComplete()
    {
    }

    public void GraphicUpdateComplete()
    {
    }

    public bool IsDestroyed() => this == null;

    private static bool IsShown(Scrollbar bar) => bar.gameObject.activeSelf && bar.transform.localScale != Vector3.zero;

    // Unity reports an error for a graphic turned off during a layout pass, so an unneeded bar is scaled away here and
    // left for the scroll view to turn off in its next update.
    private static void Show(Scrollbar bar, bool shown)
    {
        bar.transform.localScale = shown ? Vector3.one : Vector3.zero;
        if (shown)
            bar.gameObject.SetActive(true);
    }

    private void Awake() => _scroll = GetComponent<ScrollRect>();

    private void OnEnable() => CanvasUpdateRegistry.RegisterCanvasElementForLayoutRebuild(this);

    private void OnDisable() => CanvasUpdateRegistry.UnRegisterCanvasElementForRebuild(this);

    private void OnContentResized()
    {
        if (!isActiveAndEnabled)
            return;
        CanvasUpdateRegistry.RegisterCanvasElementForLayoutRebuild(this);
        if (!BarFits)
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
    }

    // On the content: a change of its height alone doesn't reach the scroll view's layout.
    private sealed class ContentHeight : MonoBehaviour
    {
        private ScrollListFit? _fit;

        private void OnRectTransformDimensionsChange()
        {
            if (_fit == null)
                _fit = GetComponentInParent<ScrollListFit>();
            if (_fit != null)
                _fit.OnContentResized();
        }
    }
}
