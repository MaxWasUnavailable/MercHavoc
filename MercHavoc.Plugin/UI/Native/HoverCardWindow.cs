using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The window of a <see cref="HoverCard" />: a column of rows in the Engineering tab's window, at a width and the rows'
///     height. It has a root canvas of its own, laid out as the widgets' root canvas, as a widget added to or taken from a
///     canvas costs milliseconds in proportion to all that canvas holds. The canvas has no raycaster, so the card takes no
///     pointer input. Hidden, the window stays with its last card, transparent. Each card's rows replace the last one's,
///     except the stat rows of an item, which are kept.
/// </summary>
internal sealed class HoverCardWindow : MonoBehaviour
{
    private const int Padding = 12;

    private Canvas _canvas = null!;
    private CanvasGroup _group = null!;
    private Transform _backdrop = null!;
    private ItemStatRows? _item;
    private bool _usesItem;
    private Func<RectTransform, Vector2, Vector2>? _place;

    /// <summary>The root canvas of the widgets it shows cards of.</summary>
    public Canvas Root { get; private set; } = null!;

    private RectTransform Rect => (RectTransform)transform;

    /// <summary>A hidden window for the widgets of <paramref name="root" />, in its scene.</summary>
    public static HoverCardWindow Create(Canvas root)
    {
        var screen = new GameObject("MercHavoc.HoverCards", typeof(RectTransform)) { layer = root.gameObject.layer };
        SceneManager.MoveGameObjectToScene(screen, root.gameObject.scene);
        var canvas = screen.AddComponent<Canvas>();
        canvas.renderMode = root.renderMode;
        canvas.worldCamera = root.worldCamera;
        canvas.planeDistance = root.planeDistance;
        canvas.additionalShaderChannels = root.additionalShaderChannels;

        var card = (RectTransform)new GameObject("MercHavoc.HoverCard", typeof(RectTransform)) { layer = screen.layer }.transform;
        card.SetParent(screen.transform, false);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0f, 1f);
        var column = card.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(Padding, Padding, Padding, Padding);
        column.spacing = 4f;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var window = card.gameObject.AddComponent<HoverCardWindow>();
        window.Root = root;
        window._canvas = canvas;
        window._group = card.gameObject.AddComponent<CanvasGroup>();
        var backdrop = NativeWidgets.Backdrop(card);
        NativeWidgets.Layout(backdrop).ignoreLayout = true;
        window._backdrop = backdrop;
        window.Hide();
        return window;
    }

    /// <summary>Removes the window with its canvas.</summary>
    public void Destroy() => Destroy(_canvas.gameObject);

    /// <summary>
    ///     Shows the rows <paramref name="fill" /> builds, <paramref name="width" /> wide, over <paramref name="host" />, with
    ///     its top left where <paramref name="place" /> puts a card of its size on the screen.
    /// </summary>
    public void Show(Canvas host, Action<Transform> fill, float width, Func<RectTransform, Vector2, Vector2> place)
    {
        _canvas.scaleFactor = Root.scaleFactor;
        _canvas.referencePixelsPerUnit = Root.referencePixelsPerUnit;
        _canvas.sortingLayerID = host.sortingLayerID;
        _canvas.sortingOrder = host.sortingOrder + 1;

        Clear();
        Rect.sizeDelta = new Vector2(width, Rect.sizeDelta.y);
        _usesItem = false;
        fill(transform);
        if (_item != null)
            _item.gameObject.SetActive(_usesItem);
        LayoutRebuilder.ForceRebuildLayoutImmediate(Rect);
        _place = place;
        _group.alpha = 1f;
        enabled = true;
        LateUpdate();
    }

    /// <summary>Hides the card.</summary>
    public void Hide()
    {
        _group.alpha = 0f;
        _place = null;
        enabled = false;
    }

    /// <summary>Adds the stat rows of <paramref name="item" />.</summary>
    public void ItemProperties(ItemData item)
    {
        _usesItem = true;
        if (_item == null)
        {
            _item = NativeWidgets.ItemProperties(transform, item).GetComponent<ItemStatRows>();
            return;
        }

        _item.gameObject.SetActive(true);
        _item.transform.SetAsLastSibling();
        _item.Show(item);
    }

    // The rows grow to fit after they are built, and the page scrolls.
    private void LateUpdate()
    {
        if (_place?.Invoke((RectTransform)_canvas.transform, Rect.rect.size) is { } place && place != Rect.anchoredPosition)
            Rect.anchoredPosition = place;
    }

    private void Clear()
    {
        for (var i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i);
            if (child != _backdrop && (_item == null || child != _item.transform))
                DestroyImmediate(child.gameObject);
        }
    }
}
