using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.ModMenu.UI;

/// <summary>
///     Keeps a menu's window tall enough for its column of buttons and the button anchored under it: whenever the column
///     shows or its children change, the window takes the height it was made with, or the height they need if that is
///     more.
/// </summary>
internal sealed class MenuFit : MonoBehaviour
{
    private readonly Vector3[] _corners = new Vector3[4];
    private RectTransform _window = null!;
    private float _height;
    private bool _dirty = true;

    /// <summary>Fits <paramref name="window" /> to <paramref name="column" />, a vertical layout group, and the button beside it in the hierarchy.</summary>
    public static void Attach(RectTransform column, RectTransform window)
    {
        var fit = column.gameObject.AddComponent<MenuFit>();
        fit._window = window;
        fit._height = window.sizeDelta.y;
    }

    private void OnEnable() => _dirty = true;

    private void OnTransformChildrenChanged() => _dirty = true;

    private void LateUpdate()
    {
        if (!_dirty)
            return;
        _dirty = false;
        var column = (RectTransform)transform;
        var below = column.parent.Cast<RectTransform>().FirstOrDefault(part => part != column && part.gameObject.activeSelf && part.GetComponent<Button>() != null);
        if (below == null)
            return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(column);
        var group = GetComponent<VerticalLayoutGroup>();
        var gap = group == null ? 0f : Mathf.Max(0f, group.spacing - group.padding.bottom);
        var grow = LayoutUtility.GetPreferredHeight(column) + gap - (Top(column) - Top(below));
        var height = Mathf.Max(_height, _window.sizeDelta.y + grow);
        // A window anchored at its top keeps its top edge, one in the middle of the screen its middle.
        _window.anchoredPosition += new Vector2(0f, (_window.pivot.y - _window.anchorMax.y) * (height - _window.sizeDelta.y));
        _window.sizeDelta = new Vector2(_window.sizeDelta.x, height);
    }

    private float Top(RectTransform rect)
    {
        rect.GetWorldCorners(_corners);
        return _window.InverseTransformPoint(_corners[1]).y;
    }
}
