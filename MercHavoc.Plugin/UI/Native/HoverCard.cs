using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MercHavoc.Common.Commands;
using UnityEngine;
using UnityEngine.EventSystems;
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
///     pointer enter, outside a drag, the widget's fill builds the card's rows in the window all widgets share
///     (<see cref="HoverCardWindow" />), over the nearest canvas that sorts on its own (the menu's root canvas, a modal
///     screen's layer). It sits on its <see cref="HoverSide" /> of the widget, on the screen, and follows the widget's place
///     and its own size. One card shows at a time; it hides on pointer exit, when its widget is disabled or destroyed (a
///     page rebuild) and on <see cref="Hide()" />. The first card of each kind is built unseen in the frame after its page, as
///     what the later cards reuse takes tens of milliseconds to make.
/// </summary>
internal sealed class HoverCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float Width = 460f;
    private const float Gap = 12f;
    private const float NearGap = 4f;
    private static readonly Vector3[] Corners = new Vector3[4];
    private static readonly HashSet<MethodInfo> Prepared = [];

    private static ILogger _logger = null!;
    private static HoverCard? _shown;
    private static HoverCardWindow? _window;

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

    /// <summary>
    ///     The rows of <paramref name="item" />'s stats (<see cref="NativeWidgets.ItemProperties" />) on
    ///     <paramref name="card" />, whose window reuses them for the next card.
    /// </summary>
    public static void ItemProperties(Transform card, ItemData item) => card.GetComponent<HoverCardWindow>().ItemProperties(item);

    /// <summary>Hides the card shown, if any.</summary>
    public static void Hide()
    {
        if (_window != null)
            _window.Hide();
        _shown = null;
    }

    /// <summary>Shows this widget's card, replacing any other; false when it couldn't be built (logged).</summary>
    public bool Show()
    {
        var host = Host(transform);
        if (host == null)
        {
            Hide();
            return false;
        }

        try
        {
            WindowOver(host).Show(host, _fill, _width, Place);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not show the card of {Title}", e);
            Hide();
            return false;
        }

        _shown = this;
        return true;
    }

    // The first card of its kind is built in the frame after the widget's, which has the page's own work.
    private IEnumerator Start()
    {
        if (Prepared.Contains(_fill.Method))
            yield break;
        yield return null;
        if (_shown != null || Prepared.Contains(_fill.Method))
            yield break;
        Show();
        Prepared.Add(_fill.Method);
        Hide();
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

    // The nearest canvas above the widget that sorts on its own.
    private static Canvas? Host(Transform widget)
    {
        foreach (var canvas in widget.GetComponentsInParent<Canvas>())
            if (canvas.isRootCanvas || canvas.overrideSorting)
                return canvas;
        return null;
    }

    // The window of the cards over the host's root canvas.
    private static HoverCardWindow WindowOver(Canvas host)
    {
        if (_window != null && _window.Root == host.rootCanvas)
            return _window;
        if (_window != null)
            _window.Destroy();
        Prepared.Clear();
        return _window = HoverCardWindow.Create(host.rootCanvas);
    }

    // The place of the card's top left on its side of the widget, kept inside the screen: in the space of its canvas, which
    // coincides with the widget's root canvas.
    private Vector2 Place(RectTransform screen, Vector2 size)
    {
        ((RectTransform)transform).GetWorldCorners(Corners);
        var bottomLeft = (Vector2)screen.InverseTransformPoint(Corners[0]);
        var topRight = (Vector2)screen.InverseTransformPoint(Corners[2]);
        var bounds = screen.rect;

        var centre = (bottomLeft.x + topRight.x) / 2f;
        var (x, y) = _side switch
        {
            HoverSide.Above => (centre - size.x / 2f, topRight.y + NearGap + size.y),
            HoverSide.Below => (centre - size.x / 2f, bottomLeft.y - NearGap),
            _ => (Beside(bottomLeft.x, topRight.x, size.x, bounds), topRight.y)
        };
        x = Mathf.Clamp(x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x));
        y = Mathf.Clamp(y, Mathf.Min(bounds.yMax, bounds.yMin + size.y), bounds.yMax);
        return new Vector2(x, y);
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
