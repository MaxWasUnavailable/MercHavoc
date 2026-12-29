using System;
using System.Collections.Generic;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     A modal window over the main game menu's tabs, or over another canvas: the canvas's last child, a dimmed
///     full-screen layer that takes every pointer press, and over it the Engineering tab's window with a refusal line (its
///     height reserved, so a refusal doesn't move the page) and the page. While it is open the tabs take no input
///     (<see cref="MenuTabs.Blocked" />, its own <see cref="CanvasGroup" /> ignores the parent groups) and it is in the
///     block list of every <see cref="PanelNavigation" />, so Escape and Back neither close a panel under it nor open the
///     escape menu, unless it opens under the escape menu (<see cref="EscapeMenu" />); a screen that handles them itself
///     subscribes to the game's input events. Like a tab root it builds
///     its page at the end of a frame after an action (<see cref="Run" />, refusals on its own line), keeps its scroll
///     lists where they were and the control under the pointer lit (<see cref="HoverState" />). A page that throws is logged
///     and replaced by its fallback. A subclass declares <c>PanelNavigation._blockList</c> as a requirement of its feature.
/// </summary>
internal abstract class ModalScreen : MonoBehaviour
{
    private const int Padding = 16;
    private const float RefusalLineHeight = 26f;
    private const int SortingOrder = 100;
    private static readonly Color DimColor = new(0f, 0f, 0f, 0.75f);
    private static int _openScreens;

    private readonly ScrollPositions _scroll = new();
    private readonly List<PanelNavigation> _navigation = [];
    private CanvasGroup? _cover;
    private bool _ownCover;
    private RectTransform _frame = null!;
    private RectTransform _pageRoot = null!;
    private TMP_Text _notice = null!;
    private PageActions _actions = null!;
    private bool _built;

    /// <summary>True while a modal screen is open.</summary>
    public static bool AnyOpen => _openScreens > 0;

    /// <summary>The log the screen's failures go to.</summary>
    protected ILogger Logger { get; private set; } = null!;

    /// <summary>
    ///     Opens a screen of type <typeparamref name="T" /> named <paramref name="name" /> over the tabs, its window spanning
    ///     <paramref name="min" /> to <paramref name="max" /> of the screen, set up by <paramref name="setUp" /> before its
    ///     first build. With <paramref name="over" /> it opens over that root canvas instead, whose other controls take no
    ///     input meanwhile. With <paramref name="underMenu" />, the escape menu of its canvas, it leaves Escape and Back to the
    ///     menu and stays behind that.
    /// </summary>
    /// <exception cref="InvalidOperationException">The tabs aren't installed, or the screen couldn't be built; nothing is left open.</exception>
    protected static T Open<T>(string name, Vector2 min, Vector2 max, ILogger logger, Action<T> setUp, Canvas? over = null,
        UiEscapeMenuManager? underMenu = null) where T : ModalScreen
    {
        var canvas = over != null ? over : MenuTabs.Canvas ?? throw new InvalidOperationException("The merc menu tabs are not installed.");
        var host = new GameObject(name, typeof(RectTransform));
        try
        {
            var dim = (RectTransform)host.transform;
            dim.SetParent(canvas.transform, false);
            dim.SetAsLastSibling();
            Stretch(dim, Vector2.zero, Vector2.one);
            var image = host.AddComponent<Image>();
            image.color = DimColor;
            image.raycastTarget = true;
            host.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            if (underMenu != null)
                dim.SetSiblingIndex(ChildHolding(canvas.transform, underMenu.transform).GetSiblingIndex());
            else
                Raise(host, canvas);

            var window = (RectTransform)new GameObject($"{name}Window", typeof(RectTransform)).transform;
            window.SetParent(dim, false);
            Stretch(window, min, max);
            var frame = NativeWidgets.Column(NativeWidgets.Backdrop(window), Padding / 2f);
            frame.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding, Padding);
            var notice = NativeWidgets.Label(frame, "", NativeWidgets.RefusalColor);
            NativeWidgets.Layout(notice).minHeight = RefusalLineHeight;
            var page = (RectTransform)new GameObject("MercHavoc.Page", typeof(RectTransform)).transform;
            page.SetParent(frame, false);
            var layout = NativeWidgets.Layout(page);
            layout.flexibleWidth = layout.flexibleHeight = 1f;

            var screen = host.AddComponent<T>();
            screen.Logger = logger;
            screen._actions = new PageActions(logger, screen.ShowRefusal);
            screen._frame = frame;
            screen._notice = notice;
            screen._pageRoot = page;
            setUp(screen);
            screen.EscapeMenu = underMenu;
            if (underMenu == null)
                screen.HoldEscape();
            MenuTabs.Blocked = true;
            if (over != null)
                screen.Cover(over);
            var eventSystem = EventSystem.current;
            if (eventSystem != null)
                eventSystem.SetSelectedGameObject(null);
            return screen;
        }
        catch
        {
            Destroy(host);
            throw;
        }
    }

    /// <summary>The escape menu that opens in front of the screen, or null when Escape and Back stay with the screen.</summary>
    protected UiEscapeMenuManager? EscapeMenu { get; private set; }

    /// <summary>Whether the refusal line keeps its height while it is empty.</summary>
    protected virtual bool KeepsRefusalLine => true;

    /// <summary>Whether another modal screen is open over or under this one.</summary>
    protected static bool SharesTheMenu => _openScreens > 1;

    /// <summary>Builds the page into <paramref name="context" />'s root, which is empty.</summary>
    protected abstract void Build(PageContext context);

    /// <summary>Builds what replaces a page that threw into <paramref name="root" />.</summary>
    protected abstract void BuildFallback(RectTransform root);

    /// <summary>Called when not even the fallback could be built, before the screen closes; logs <paramref name="e" />.</summary>
    protected virtual void OnBuildFailed(Exception e) => Logger.Error($"{name} failed to build; it closes", e);

    /// <summary>Called once the screen has closed, before it is destroyed.</summary>
    protected virtual void OnClosed()
    {
    }

    /// <summary>Runs a page action, then rebuilds the page; a refusal shows on the refusal line until the next action.</summary>
    protected void Run(Action action) => _actions.Run(action);

    /// <summary>
    ///     Runs a page action and shows what it changed in place with <paramref name="show" />, as
    ///     <see cref="PageContext.Change(Action, Action)" /> does.
    /// </summary>
    protected void Change(Action action, Action show) => _actions.Change(action, show);

    /// <summary>Rebuilds the page at the end of the frame.</summary>
    protected void Rebuild() => _actions.Rebuild();

    /// <summary>Closes the screen, unblocks the tabs and rebuilds the tab shown.</summary>
    protected void Close()
    {
        foreach (var navigation in _navigation)
            if (navigation != null)
                navigation._blockList.Remove(gameObject);
        _navigation.Clear();
        // Another screen can be open under this one.
        MenuTabs.Blocked = _openScreens > 1;
        Uncover();
        try
        {
            MenuTabs.Refresh();
            OnClosed();
        }
        finally
        {
            Destroy(gameObject);
        }
    }

    private void Awake() => _openScreens++;

    private void OnDestroy() => _openScreens--;

    protected virtual void LateUpdate()
    {
        if (!_actions.Due)
            return;
        try
        {
            BuildPage();
        }
        catch (Exception e)
        {
            // Not even the fallback could be built: the menu is left usable rather than blocked with no way out.
            OnBuildFailed(e);
            Close();
        }
    }

    private void BuildPage()
    {
        var entered = !_built;
        if (!entered && !_actions.ToTop)
            _scroll.Save(_pageRoot);
        else
            _scroll.Clear();
        _built = true;
        _actions.Built();
        var hovered = HoverState.IsOver(_pageRoot);
        NativeWidgets.Clear(_pageRoot);
        ShowRefusal();

        LayoutRebuilder.ForceRebuildLayoutImmediate(_frame);
        try
        {
            Build(new PageContext(_pageRoot, ActiveOutfit.Company!, entered, _actions));
        }
        catch (Exception e)
        {
            Logger.Error($"{name} failed to build", e);
            NativeWidgets.Clear(_pageRoot);
            BuildFallback(_pageRoot);
        }

        _scroll.Restore(_pageRoot);
        if (hovered)
            HoverState.Restore(_pageRoot);
    }

    private void ShowRefusal()
    {
        _notice.text = _actions.Refusal ?? "";
        _notice.gameObject.SetActive(KeepsRefusalLine || _actions.Refusal != null);
    }

    // Drawn and hit-tested above the menu's panels, some of which sort above their canvas's last child.
    private static void Raise(GameObject host, Canvas canvas)
    {
        var layer = host.AddComponent<Canvas>();
        layer.overrideSorting = true;
        layer.sortingLayerID = canvas.sortingLayerID;
        layer.sortingOrder = canvas.sortingOrder + SortingOrder;
        host.AddComponent<GraphicRaycaster>();
    }

    // The child of root that part is, or is in.
    private static Transform ChildHolding(Transform root, Transform part)
    {
        while (part.parent != root)
            part = part.parent;
        return part;
    }

    private void HoldEscape()
    {
        foreach (var navigation in Object.FindObjectsByType<PanelNavigation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            navigation._blockList.Add(gameObject);
            _navigation.Add(navigation);
        }
    }

    private void Cover(Canvas canvas)
    {
        _cover = canvas.GetComponent<CanvasGroup>();
        _ownCover = _cover == null;
        if (_ownCover)
            _cover = canvas.gameObject.AddComponent<CanvasGroup>();
        _cover!.interactable = false;
    }

    private void Uncover()
    {
        if (_cover == null)
            return;
        _cover.interactable = true;
        if (_ownCover)
            Destroy(_cover);
        _cover = null;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
