using System;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The mod root of a tab: the Engineering tab's window backdrop over the tab's panel, a line for refusals and the
///     page area its <see cref="ITabPage" /> builds into. Shown and hidden with the panel by the tab's toggle; it
///     rebuilds the page at the end of a frame in which it was shown or asked to. A tab without a registered page shows
///     its title and an "Open hub" button to the outfit hub window.
/// </summary>
internal sealed class TabRoot : MonoBehaviour
{
    private const float Inset = 6f;
    private const int Padding = 16;
    private const float PlaceholderButtonWidth = 320f;
    private const string PageFailed = "This page failed to build; see the log.";

    private ILogger _logger = null!;
    private RectTransform _page = null!;
    private TMP_Text _notice = null!;
    private string? _refusal;
    private bool _dirty;
    private bool _entered;
    private Action<PageContext>? _sample;

    /// <summary>The tab this root fills.</summary>
    public MenuTab Tab { get; private set; }

    internal static TabRoot Create(MenuTab tab, Transform panel, ILogger logger)
    {
        var backdrop = NativeWidgets.Backdrop(panel);        backdrop.name = $"MercHavoc.TabRoot {tab}";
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
        root._notice = notice;
        root._page = page;
        return root;
    }

    /// <summary>Rebuilds the page at the end of the frame.</summary>
    public void Rebuild() => _dirty = true;

    /// <summary>Shows the widget kit's sample page instead of the tab's page until the tab is shown again.</summary>
    public void ShowSample(Action<PageContext> sample)
    {
        _sample = sample;
        _refusal = null;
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
        for (var i = _page.childCount - 1; i >= 0; i--)
            DestroyImmediate(_page.GetChild(i).gameObject);
        _notice.text = _refusal ?? "";
        _notice.gameObject.SetActive(_refusal != null);

        var company = ActiveOutfit.Company;
        if (!MercMode.State.IsActive || company == null)
            return;

        var context = new PageContext(_page, company, _entered, Run, Rebuild);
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
            for (var i = _page.childCount - 1; i >= 0; i--)
                DestroyImmediate(_page.GetChild(i).gameObject);
            NativeWidgets.Label(NativeWidgets.Column(_page), PageFailed, NativeWidgets.RefusalColor);
        }
    }

    private void Run(Action action)
    {
        _refusal = MenuAction.Run(action, _logger);
        _dirty = true;
    }

    // A tab without a page: its title and a button that opens the outfit hub window on the matching tab.
    private void BuildPlaceholder(PageContext context)
    {
        var column = NativeWidgets.Column(context.Root);
        NativeWidgets.Header(column, MenuTabs.Title(Tab));
        NativeWidgets.Label(column, "This screen is in the outfit hub window.");
        var row = NativeWidgets.Row(column, expandWidth: false);
        var button = NativeWidgets.Button(row, "Open hub", () => context.Run(OpenHub));
        NativeWidgets.Layout(button).preferredWidth = PlaceholderButtonWidth;
    }

    private void OpenHub()
    {
        var hub = HubMenu.Instance;
        if (hub == null)
            throw new InvalidOperationException("The hub isn't running.");
        hub.Open(Tab == MenuTab.Bay ? UnitBayTab.TabTitle : null);
    }
}
