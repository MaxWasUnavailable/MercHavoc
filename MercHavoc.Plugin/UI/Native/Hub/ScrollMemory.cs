using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     A <see cref="NativeWidgets.ScrollList" /> that keeps its scroll position across its page's rebuilds, so an action
///     in a long list leaves the list where it was.
/// </summary>
internal sealed class ScrollMemory
{
    private float _offset;
    private RectTransform? _content;

    /// <summary>Adds the scroll list to <paramref name="parent" /> and returns its content.</summary>
    public RectTransform List(Transform parent)
    {
        var content = NativeWidgets.ScrollList(parent);
        var scroll = content.GetComponentInParent<ScrollRect>();
        scroll.onValueChanged.AddListener(_ => _offset = content.anchoredPosition.y);
        _content = content;
        return content;
    }

    /// <summary>Scrolls back to the top on the next <see cref="Restore" />.</summary>
    public void Forget() => _offset = 0f;

    /// <summary>
    ///     Lays out <paramref name="root" />, the page's root, and scrolls the list to where it was; called once the page
    ///     is built.
    /// </summary>
    public void Restore(RectTransform root)
    {
        var offset = _offset;
        if (_content == null || offset <= 0f)
            return;

        HubRows.LayOut(root);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
        var viewport = (RectTransform)_content.parent;
        var max = Mathf.Max(0f, _content.rect.height - viewport.rect.height);
        _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, Mathf.Min(offset, max));
    }
}
