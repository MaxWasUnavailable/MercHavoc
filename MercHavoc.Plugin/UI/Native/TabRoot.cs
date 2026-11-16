using System;
using System.Collections.Generic;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Bay = MercHavoc.Plugin.Units.UnitBay;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The mod root of a tab: the Engineering tab's window backdrop over the tab's panel, a line for refusals and notices
///     (<see cref="Notices" />) and the page area its <see cref="ITabPage" /> builds into. Shown and hidden with the panel
///     by the tab's toggle; it rebuilds the page at the end of a frame in which it was shown or asked to, laid out first so
///     the page can read its rect, and scrolls the page's scroll lists back to where they were unless the tab was just
///     shown or the page asked for the top. Its buttons take no input while the vehicle builder covers it.
/// </summary>
internal sealed class TabRoot : MonoBehaviour
{
    private const float Inset = 6f;
    private const int Padding = 16;
    private const string PageFailed = "This page failed to build; see the log.";
    private const string NoPage = "Nothing to show here; see the log.";

    private readonly List<float> _scrollOffsets = [];
    private ILogger _logger = null!;
    private RectTransform _frame = null!;
    private RectTransform _page = null!;
    private TMP_Text _notice = null!;
    private CanvasGroup _group = null!;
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
        root._group = backdrop.gameObject.AddComponent<CanvasGroup>();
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
    }

    private void LateUpdate()
    {
        var takesInput = !(Bay.IsAvailable && BuilderPanel.IsOpen());
        if (_group.interactable != takesInput)
            _group.interactable = _group.blocksRaycasts = takesInput;
        if (!_dirty)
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
        var keepScroll = !_entered && !_scrollToTop;
        _scrollToTop = false;
        _scrollOffsets.Clear();
        if (keepScroll)
            foreach (var scroll in _page.GetComponentsInChildren<ScrollRect>())
                _scrollOffsets.Add(scroll.content != null ? scroll.content.anchoredPosition.y : 0f);

        Clear();
        if (Notices.Take() is { } notice)
            _refusal = notice;
        _notice.text = _refusal ?? "";
        _notice.gameObject.SetActive(_refusal != null);

        var company = ActiveOutfit.Company;
        if (!MercMode.State.IsActive || company == null)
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

        RestoreScroll();
    }

    private void Clear()
    {
        for (var i = _page.childCount - 1; i >= 0; i--)
            DestroyImmediate(_page.GetChild(i).gameObject);
    }

    // Puts each scroll list back where the one in its place was; the scroll view clamps it once the list is laid out.
    private void RestoreScroll()
    {
        var scrolls = _page.GetComponentsInChildren<ScrollRect>();
        for (var i = 0; i < scrolls.Length && i < _scrollOffsets.Count; i++)
            if (scrolls[i].content != null)
                scrolls[i].content.anchoredPosition = new Vector2(scrolls[i].content.anchoredPosition.x, _scrollOffsets[i]);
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
