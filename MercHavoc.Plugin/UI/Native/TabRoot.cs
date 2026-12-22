using System;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Bay = MercHavoc.Plugin.Units.UnitBay;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The mod root of a tab: the Engineering tab's window backdrop over the tab's panel, a line for refusals and notices
///     (<see cref="Notices" />) and the page area its <see cref="ITabPage" /> builds into. Shown and hidden with the panel
///     by the tab's toggle; it rebuilds the page at the end of a frame in which it was shown, asked to or days passed on the outfit's calendar, laid out first so
///     the page can read its rect, and scrolls the page's scroll lists back to where they were unless the tab was just
///     shown or the page asked for the top; a rebuild waits while the left pointer button is held and keeps the control under the pointer lit (<see cref="HoverState" />). While the vehicle builder covers it, the page and its refusal line are hidden
///     and take no input, so only the window backdrop shows behind the builder.
/// </summary>
internal sealed class TabRoot : MonoBehaviour
{
    private const float Inset = 6f;
    private const int Padding = 16;
    private const string PageFailed = "This page failed to build; see the log.";
    private const string NoPage = "Nothing to show here; see the log.";

    private readonly ScrollPositions _scroll = new();
    private ILogger _logger = null!;
    private RectTransform _frame = null!;
    private RectTransform _page = null!;
    private TMP_Text _notice = null!;
    private CanvasGroup _content = null!;
    private string? _refusal;
    private bool _dirty;
    private bool _entered;
    private bool _scrollToTop;
    private Action<PageContext>? _sample;

    /// <summary>The tab this root fills.</summary>
    public MenuTab Tab { get; private set; }

    internal static TabRoot Create(MenuTab tab, Transform panel, ILogger logger)
    {
        var backdrop = NativeWidgets.Backdrop(panel);
        backdrop.name = $"MercHavoc.TabRoot {tab}";
        backdrop.offsetMin = new Vector2(Inset, Inset);
        backdrop.offsetMax = new Vector2(-Inset, -Inset);

        var frame = NativeWidgets.Column(backdrop, Padding / 2f);
        frame.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding, Padding);
        var notice = NativeWidgets.Label(frame, "", NativeWidgets.RefusalColor);
        notice.gameObject.SetActive(false);
        var page = (RectTransform)new GameObject("MercHavoc.Page", typeof(RectTransform)).transform;
        page.SetParent(frame, false);
        var layout = NativeWidgets.Layout(page);
        layout.flexibleWidth = layout.flexibleHeight = 1f;

        var root = backdrop.gameObject.AddComponent<TabRoot>();
        root.Tab = tab;
        root._logger = logger;
        root._frame = frame;
        root._notice = notice;
        root._page = page;
        root._content = frame.gameObject.AddComponent<CanvasGroup>();
        return root;
    }

    /// <summary>Rebuilds the page at the end of the frame.</summary>
    public void Rebuild() => _dirty = true;

    /// <summary>Starts the page's scroll lists at the top on the next build.</summary>
    public void ScrollToTop() => _scrollToTop = true;

    /// <summary>Shows the widget kit's sample page instead of the tab's page until the tab is shown again.</summary>
    public void ShowSample(Action<PageContext> sample)
    {
        _sample = sample;
        _refusal = null;
        _scrollToTop = true;
        _dirty = true;
    }

    private void OnEnable()
    {
        _entered = true;
        _refusal = null;
        _sample = null;
        _dirty = true;
        ActiveOutfit.DaysPassed += Rebuild;
    }

    private void OnDisable() => ActiveOutfit.DaysPassed -= Rebuild;

    private void LateUpdate()
    {
        var shown = !(Bay.IsAvailable && BuilderPanel.IsOpen());
        if (_content.interactable != shown)
        {
            _content.interactable = _content.blocksRaycasts = shown;
            _content.alpha = shown ? 1f : 0f;
        }

        // Not while a pointer press is down: a rebuild between its press and release replaces the pressed widget, and the
        // release then clicks nothing.
        if (!_dirty || Mouse.current is { leftButton.isPressed: true })
            return;

        _dirty = false;
        try
        {
            Build();
        }
        catch (Exception e)
        {
            _logger.Error($"Failed to build the {Tab} tab", e);
        }
    }

    private void Build()
    {
        if (!_entered && !_scrollToTop)
            _scroll.Save(_page);
        else
            _scroll.Clear();
        _scrollToTop = false;

        var hovered = HoverState.IsOver(_page);
        Clear();
        if (Notices.Take() is { } notice)
            _refusal = notice;
        _notice.text = _refusal ?? "";
        _notice.gameObject.SetActive(_refusal != null);

        var company = ActiveOutfit.Company;
        if (company == null)
            return;

        LayoutRebuilder.ForceRebuildLayoutImmediate(_frame);
        var context = new PageContext(_page, company, _entered, Run, Rebuild, ScrollToTop);
        _entered = false;
        var page = TabPages.Of(Tab);
        try
        {
            if (_sample != null)
                _sample(context);
            else if (page != null)
                page.Build(context);
            else
                BuildPlaceholder(context);
        }
        catch (Exception e)
        {
            _logger.Error($"Tab page {(page == null ? "sample" : page.GetType().FullName)} failed to build", e);
            Clear();
            NativeWidgets.Label(NativeWidgets.Column(_page), PageFailed, NativeWidgets.RefusalColor);
        }

        _scroll.Restore(_page);
        if (hovered)
            HoverState.Restore(_page);
    }

    private void Clear()
    {
        for (var i = _page.childCount - 1; i >= 0; i--)
            DestroyImmediate(_page.GetChild(i).gameObject);
    }

    // Runs a page's action; its refusal replaces a notice the action gave.
    private void Run(Action action)
    {
        _refusal = MenuAction.Run(action, _logger);
        if (_refusal != null)
            Notices.Take();
        _dirty = true;
    }

    private void BuildPlaceholder(PageContext context)
    {
        var column = NativeWidgets.Column(context.Root);
        NativeWidgets.Header(column, MenuTabs.Title(Tab));
        NativeWidgets.Label(column, NoPage, NativeWidgets.MutedColor);
    }
}
