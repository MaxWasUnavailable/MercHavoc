using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab: a <see cref="SideList" /> of its pages with their status lines and beside it the selected
///     <see cref="IHubPage" /> under its title. Selecting a page changes only the list's mark and what is beside it, which
///     fades in; a rebuild of the page shown doesn't. Each arrival at the main game menu shows the first page. A page that
///     fails to build is logged and replaced by a notice under its title.
/// </summary>
internal sealed class HubTabPage : ITabPage
{
    private const float Spacing = 16f;
    private const string PageFailed = "This page failed to build; see the log.";

    private readonly IReadOnlyList<IHubPage> _pages;
    private readonly ILogger _logger;
    private int _selected;
    private bool _switched;

    public HubTabPage()
    {
        _logger = MercHavocPlugin.Log;
        _pages = HubPages.Find(typeof(HubTabPage).Assembly, _logger);
        SubPages = _pages.Select(p => p.Title).ToList();
        MenuTabs.Installed += OnInstalled;
    }

    public MenuTab Tab => MenuTab.Hub;

    public IReadOnlyList<string> SubPages { get; }

    public bool SelectSubPage(string name)
    {
        var index = SubPages.ToList().FindIndex(title => string.Equals(title, name, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            return false;

        Select(index);
        return true;
    }

    public void Build(PageContext context)
    {
        if (_pages.Count == 0)
        {
            NativeWidgets.Label(NativeWidgets.Column(context.Root), "No hub pages are available; see the log.", NativeWidgets.RefusalColor);
            return;
        }

        var row = NativeWidgets.Row(context.Root, Spacing, false);
        RectTransform column = null!;
        SelectionMarks<int> marks = null!;
        marks = SideList.Build(row, _pages.Select(p => (p.Title, StatusOf(p, context.Company))).ToList(), _selected, index => context.Change(() =>
        {
            Select(index);
            if (marks.Select(index))
                NativeWidgets.Refill(column, pane => BuildPage(context.For(context.Root, false), pane));
        }));
        column = HubRows.Pane(row, 1f, true);
        BuildPage(context, column);
    }

    // The selected page under its title.
    private void BuildPage(PageContext context, RectTransform column)
    {
        var page = _pages[_selected];
        NativeWidgets.Title(column, page.Title);
        var area = (RectTransform)new GameObject("MercHavoc.HubPage", typeof(RectTransform)).transform;
        area.SetParent(column, false);
        var layout = NativeWidgets.Layout(area);
        layout.flexibleWidth = layout.flexibleHeight = 1f;
        // Laid out now, so a page can size its content from its root's rect.
        NativeWidgets.LayOut(context.Root);

        var entered = context.Entered || _switched;
        if (_switched && !context.Entered)
            UiAnimation.FadeIn(column);
        _switched = false;
        try
        {
            page.Build(context.For(area, entered));
        }
        catch (Exception e)
        {
            _logger.Error($"Hub page '{page.Title}' failed to build", e);
            NativeWidgets.Clear(area);
            NativeWidgets.Label(NativeWidgets.Column(area), PageFailed, NativeWidgets.RefusalColor);
        }
    }

    private StatusLine? StatusOf(IHubPage page, Company company)
    {
        try
        {
            return page.Status(company);
        }
        catch (Exception e)
        {
            _logger.Error($"The status of hub page '{page.Title}' failed", e);
            return null;
        }
    }

    private void Select(int index)
    {
        if (index != _selected)
            _switched = true;
        _selected = index;
    }

    private void OnInstalled()
    {
        _selected = 0;
        _switched = true;
    }
}
