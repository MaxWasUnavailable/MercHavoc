using System;
using MercHavoc.Common.Commands;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>Where a widget's <see cref="HoverCard" /> shows.</summary>
internal enum HoverSide
{
    /// <summary>
    ///     On the side of the canvas's centre (where it covers the other tiles rather than a detail column at the page's
    ///     edge), or on the other side if it doesn't fit there, its top level with the widget's.
    /// </summary>
    Beside,

    /// <summary>Over the widget, centred on it.</summary>
    Above,

    /// <summary>Under the widget, centred on it.</summary>
    Below
}

/// <summary>
///     The card a widget shows while the pointer is over it: the stats of a tile's unit or item (<see cref="StatCards" />;
///     the market, the Unit Bay, the after-action report's salvage, the squad selection), or the number of an Overview bar. On
///     pointer enter, outside a drag, the widget's fill builds the card's rows in the Engineering tab's window, under the
///     nearest canvas that sorts on its own (the menu's root canvas, a modal screen's layer), so neither a scroll view's
///     mask nor a screen's layer hides it. It sits on its <see cref="HoverSide" /> of the widget, inside the canvas, and is
///     placed again every frame while its rows grow to fit. It takes no pointer input, so it never blocks a click or a
///     drag. One card shows at a time; it hides on pointer exit, when its widget is disabled or destroyed (a page rebuild)
///     and on <see cref="Hide()" />.
/// </summary>
internal sealed class HoverCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float Width = 460f;
    private const float Gap = 12f;
    private const float NearGap = 4f;
    private const int Padding = 12;
    private static readonly Vector3[] Corners = new Vector3[4];

    private static ILogger _logger = null!;
    private static HoverCard? _shown;
    private static RectTransform? _card;

    private Action<Transform> _fill = null!;
    private float _width;
    private HoverSide _side;

    /// <summary>The widget whose card shows, or null.</summary>
    public static HoverCard? Shown => _shown == null ? null : _shown;

    /// <summary>What the card is of, for the debug channel: the title its fill gave it.</summary>
    public string Title { get; private set; } = "";

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("hover-card", () => Shown is { } shown ? shown.Title : "none");
    }

    /// <summary>
    ///     Makes <paramref name="widget" /> show the card titled <paramref name="title" />, <paramref name="width" /> wide
    ///     and on its <paramref name="side" />, that <paramref name="fill" /> builds while the pointer is over it.
    /// </summary>
    public static HoverCard Attach(GameObject widget, string title, Action<Transform> fill, float width = Width, HoverSide side = HoverSide.Beside)
    {
        var card = widget.AddComponent<HoverCard>();
        card.Title = title;
        card._fill = fill;
        card._width = width;
        card._side = side;
        return card;
    }

    /// <summary>Hides the card shown, if any.</summary>
    public static void Hide()
    {
        if (_card != null)
            Destroy(_card.gameObject);
        _card = null;
        _shown = null;
    }

    /// <summary>Shows this widget's card, replacing any other; false when it couldn't be built (logged).</summary>
    public bool Show()
    {
        Hide();
        var host = Host(transform);
        if (host == null)
            return false;
        var card = Frame(host, _width);
        try
        {
            _fill(card);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not show the card of {Title}", e);
            Destroy(card.gameObject);
            return false;
        }

        foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        LayoutRebuilder.ForceRebuildLayoutImmediate(card);
        _card = card;
        _shown = this;
        Place(card, host);
        return true;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!eventData.dragging)
            Show();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (_shown == this)
            Hide();
    }

    private void OnDisable()
    {
        if (_shown == this)
            Hide();
    }

    private void LateUpdate()
    {
        if (_shown != this)
            return;
        if (_card == null)
            _shown = null;
        else
            Place(_card, (RectTransform)_card.parent);
    }

    // The nearest canvas above the widget that sorts on its own.
    private static RectTransform? Host(Transform widget)
    {
        foreach (var canvas in widget.GetComponentsInParent<Canvas>())
            if (canvas.isRootCanvas || canvas.overrideSorting)
                return (RectTransform)canvas.transform;
        return null;
    }

    // The card's window: a column of rows at the width and their height, taking no input.
    private static RectTransform Frame(RectTransform host, float width)
    {
        var card = (RectTransform)new GameObject("MercHavoc.HoverCard", typeof(RectTransform)).transform;
        card.SetParent(host, false);
        card.SetAsLastSibling();
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0f, 1f);
        card.sizeDelta = new Vector2(width, 0f);
        var group = card.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.ignoreParentGroups = true;

        var backdrop = NativeWidgets.Backdrop(card);
        NativeWidgets.Layout(backdrop).ignoreLayout = true;
        var column = card.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(Padding, Padding, Padding, Padding);
        column.spacing = 4f;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return card;
    }

    // On its side of the widget, kept inside the host.
    private void Place(RectTransform card, RectTransform host)
    {
        ((RectTransform)transform).GetWorldCorners(Corners);
        var bottomLeft = (Vector2)host.InverseTransformPoint(Corners[0]);
        var topRight = (Vector2)host.InverseTransformPoint(Corners[2]);
        var bounds = host.rect;
        var size = card.rect.size;

        var centre = (bottomLeft.x + topRight.x) / 2f;
        var (x, y) = _side switch
        {
            HoverSide.Above => (centre - size.x / 2f, topRight.y + NearGap + size.y),
            HoverSide.Below => (centre - size.x / 2f, bottomLeft.y - NearGap),
            _ => (Beside(bottomLeft.x, topRight.x, size.x, bounds), topRight.y)
        };
        x = Mathf.Clamp(x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x));
        y = Mathf.Clamp(y, Mathf.Min(bounds.yMax, bounds.yMin + size.y), bounds.yMax);
        card.anchoredPosition = new Vector2(x, y);
    }

    // The left edge of a card beside a widget that spans from left to right.
    private static float Beside(float left, float right, float width, Rect bounds)
    {
        var after = right + Gap;
        var before = left - Gap - width;
        return (left + right) / 2f <= bounds.center.x
            ? after + width <= bounds.xMax ? after : before
            : before >= bounds.xMin ? before : after;
    }
}
