using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Saves;
using MercHavoc.Plugin.GameMode;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab: a <see cref="SubTabBar" /> over the selected <see cref="IHubPage" />. Each arrival at the main game
///     menu shows the first page, or, while a debrief is open that hasn't been shown yet, selects the tab on the Debrief
///     page, once per outfit and contract. A page that fails to build is logged and replaced by a notice under the bar.
/// </summary>
internal sealed class HubTabPage : ITabPage
{
    private const string PageFailed = "This page failed to build; see the log.";

    private readonly IReadOnlyList<IHubPage> _pages;
    private readonly ILogger _logger;
    private int _selected;
    private bool _switched;
    private (SlotId? Slot, string Contract)? _debriefShown;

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
        var column = NativeWidgets.Column(context.Root);
        if (_pages.Count == 0)
        {
            NativeWidgets.Label(column, "No hub pages are available; see the log.", NativeWidgets.RefusalColor);
            return;
        }

        SubTabBar.Build(column, SubPages, _selected, index => context.Run(() =>
        {
            Select(index);
            context.ScrollToTop();
        }));
        var area = (RectTransform)new GameObject("MercHavoc.HubPage", typeof(RectTransform)).transform;
        area.SetParent(column, false);
        var layout = NativeWidgets.Layout(area);
        layout.flexibleWidth = layout.flexibleHeight = 1f;
        // Laid out now, so a page can size its content from its root's rect.
        NativeWidgets.LayOut(context.Root);

        var page = _pages[_selected];
        var entered = context.Entered || _switched;
        _switched = false;
        try
        {
            page.Build(new PageContext(area, context.Company, entered, context.Run, context.Rebuild, context.ScrollToTop));
        }
        catch (Exception e)
        {
            _logger.Error($"Hub page '{page.Title}' failed to build", e);
            for (var i = area.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(area.GetChild(i).gameObject);
            NativeWidgets.Label(NativeWidgets.Column(area), PageFailed, NativeWidgets.RefusalColor);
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
        if (ActiveOutfit.Company?.Debrief is not { Closed: false } debrief)
            return;
        var shown = (ActiveOutfit.SlotId, debrief.ContractId);
        if (shown == _debriefShown || !SelectSubPage(DebriefPage.PageTitle))
            return;

        _debriefShown = shown;
        MenuTabs.Select(MenuTab.Hub);
    }
}
