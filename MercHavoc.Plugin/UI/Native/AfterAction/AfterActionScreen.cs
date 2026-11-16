using System;
using System.Collections.Generic;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Debriefs;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.AfterAction;

/// <summary>
///     The after-action report: a modal window over the main game menu in merc mode, opened on every arrival there while
///     the outfit's debrief is open, so it follows each contract and comes back after a restart until it is resolved.
///     A dimmed layer under it takes every pointer press, and the tabs and the status bar take no input meanwhile
///     (<see cref="MenuTabs.Blocked" />); Escape and Back do nothing, as the screen is in the block list of the menu's
///     <see cref="PanelNavigation" />. It holds a refusal line and the page (<see cref="AfterActionPage" />), rebuilt at
///     the end of a frame after an action with its scroll lists left where they were, and closes once the debrief is
///     closed. A page that fails to build is replaced by a notice with "Continue", which closes the debrief without
///     picks; a screen that can't open or build at all leaves the menu usable, and the open debrief is closed with
///     <c>merc debrief close</c> (<see cref="Unavailable" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
internal sealed class AfterActionScreen : MonoBehaviour
{
    internal const string FeatureName = "After-action report";
    private const int Padding = 16;
    private const float RefusalLineHeight = 26f;
    private const float ActionWidth = 420f;
    private const string PageFailed = "The after-action report failed to build; see the log. Continue closes it without claiming salvage.";
    private static readonly Color DimColor = new(0f, 0f, 0f, 0.75f);
    private static readonly Vector2 WindowMin = new(0.06f, 0.05f);
    private static readonly Vector2 WindowMax = new(0.94f, 0.9f);

    private static ILogger _logger = null!;
    private static AfterActionScreen? _open;
    private static string? _failure;
    private static string? _warnedContract;

    private readonly ScrollPositions _scroll = new();
    private readonly List<PanelNavigation> _navigation = [];
    private AfterActionPage _page = null!;
    private RectTransform _frame = null!;
    private RectTransform _pageRoot = null!;
    private TMP_Text _notice = null!;
    private string? _refusal;
    private bool _dirty = true;
    private bool _built;
    private bool _scrollToTop;

    /// <summary>True while the after-action report covers the main game menu.</summary>
    public static bool IsOpen => _open != null;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("after-action", () => _open != null ? $"open for contract {_open._page.ContractId}" : _failure ?? "closed");
        if (!Features.IsEnabled(typeof(AfterActionScreen)))
        {
            logger.Warn($"Feature '{FeatureName}' is unavailable; an open debrief is closed with 'merc debrief close [<pick>...]'");
            return;
        }

        MenuTabs.Installed += Open;
    }

    /// <summary>
    ///     Why the after-action report of <paramref name="debrief" /> can't be shown in the menu now, or null when it can.
    ///     The first time for a contract it is logged with the way to close the debrief from the debug channel.
    /// </summary>
    internal static string? Unavailable(Debrief debrief)
    {
        var reason = !Features.IsEnabled(typeof(AfterActionScreen)) ? $"feature '{FeatureName}' is disabled"
            : !MenuTabs.IsInstalled ? "the merc-mode menu tabs are not installed"
            : _failure;
        if (reason != null && _warnedContract != debrief.ContractId)
        {
            _warnedContract = debrief.ContractId;
            _logger.Warn($"The after-action report of contract '{debrief.ContractName}' can't be shown: {reason}; close it with 'merc debrief close [<pick>...]'");
        }

        return reason;
    }

    // The debrief the report is for: the running outfit's open one.
    private static Debrief? OpenDebrief() =>
        MercMode.State.IsActive && ActiveOutfit.Company is { HasEnded: false, Debrief: { Closed: false } debrief } ? debrief : null;

    // Opens the report over the freshly installed tabs while the debrief is open; a failure leaves the menu usable.
    private static void Open()
    {
        _failure = null;
        if (OpenDebrief() is not { } debrief)
            return;

        var host = new GameObject("MercHavoc.AfterAction", typeof(RectTransform));
        try
        {
            var canvas = MenuTabs.Canvas ?? throw new InvalidOperationException("the menu tabs have no canvas");
            Build(host, canvas.transform, debrief);
        }
        catch (Exception e)
        {
            Destroy(host);
            _open = null;
            Fail($"it failed to open ({e.Message})", debrief, e);
            return;
        }

        MenuTabs.Blocked = true;
        var eventSystem = EventSystem.current;
        if (eventSystem != null)
            eventSystem.SetSelectedGameObject(null);
        _logger.Info($"Opened the after-action report of contract '{debrief.ContractName}'");
    }

    private static void Fail(string reason, Debrief debrief, Exception e)
    {
        _failure = reason;
        _logger.Error($"The after-action report of contract '{debrief.ContractName}' {reason}", e);
        Unavailable(debrief);
    }

    private static void Build(GameObject host, Transform canvas, Debrief debrief)
    {
        var dim = (RectTransform)host.transform;
        dim.SetParent(canvas, false);
        dim.SetAsLastSibling();
        Stretch(dim, Vector2.zero, Vector2.one);
        var image = host.AddComponent<Image>();
        image.color = DimColor;
        image.raycastTarget = true;
        // Takes input whatever group blocks the tabs.
        host.AddComponent<CanvasGroup>().ignoreParentGroups = true;

        var window = (RectTransform)new GameObject("MercHavoc.AfterActionWindow", typeof(RectTransform)).transform;
        window.SetParent(dim, false);
        Stretch(window, WindowMin, WindowMax);
        var frame = NativeWidgets.Column(NativeWidgets.Backdrop(window), Padding / 2f);
        frame.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding, Padding);
        // The refusal line keeps its height when empty, so a refusal doesn't move the page.
        var notice = NativeWidgets.Label(frame, "", NativeWidgets.RefusalColor);
        NativeWidgets.Layout(notice).minHeight = RefusalLineHeight;
        var page = (RectTransform)new GameObject("MercHavoc.Page", typeof(RectTransform)).transform;
        page.SetParent(frame, false);
        var layout = NativeWidgets.Layout(page);
        layout.flexibleWidth = layout.flexibleHeight = 1f;

        var screen = host.AddComponent<AfterActionScreen>();
        screen._page = new AfterActionPage(debrief, _logger);
        screen._frame = frame;
        screen._notice = notice;
        screen._pageRoot = page;
        // Escape and Back leave the menu's panels and escape menu alone while the report is shown.
        foreach (var navigation in Object.FindObjectsByType<PanelNavigation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            navigation._blockList.Add(host);
            screen._navigation.Add(navigation);
        }

        _open = screen;
    }

    private void LateUpdate()
    {
        if (OpenDebrief()?.ContractId != _page.ContractId)
        {
            Close();
            return;
        }

        if (!_dirty)
            return;
        _dirty = false;
        try
        {
            Rebuild();
        }
        catch (Exception e)
        {
            // Not even the fallback could be built: the menu is left usable rather than blocked with no way out.
            Fail($"failed to build ({e.Message})", OpenDebrief()!, e);
            Close();
        }
    }

    private void Close()
    {
        _open = null;
        foreach (var navigation in _navigation)
            if (navigation != null)
                navigation._blockList.Remove(gameObject);
        MenuTabs.Blocked = false;
        MenuTabs.Refresh();
        Destroy(gameObject);
        _logger.Info($"Closed the after-action report of contract {_page.ContractId}");
    }

    private void Rebuild()
    {
        var entered = !_built;
        if (!entered && !_scrollToTop)
            _scroll.Save(_pageRoot);
        else
            _scroll.Clear();
        _built = true;
        _scrollToTop = false;
        Clear();
        _notice.text = _refusal ?? "";

        LayoutRebuilder.ForceRebuildLayoutImmediate(_frame);
        try
        {
            _page.Build(new PageContext(_pageRoot, ActiveOutfit.Company!, entered, Run, () => _dirty = true, () => _scrollToTop = true));
        }
        catch (Exception e)
        {
            _logger.Error("The after-action report failed to build", e);
            Clear();
            var column = NativeWidgets.Column(_pageRoot);
            NativeWidgets.Label(column, PageFailed, NativeWidgets.RefusalColor);
            NativeWidgets.Layout(NativeWidgets.Button(NativeWidgets.Row(column, expandWidth: false), "Continue",
                () => Run(() => OutfitDebrief.Close([])))).preferredWidth = ActionWidth;
        }

        _scroll.Restore(_pageRoot);
    }

    private void Clear()
    {
        for (var i = _pageRoot.childCount - 1; i >= 0; i--)
            DestroyImmediate(_pageRoot.GetChild(i).gameObject);
    }

    // Runs a page action; its refusal shows until the next action.
    private void Run(Action action)
    {
        _refusal = MenuAction.Run(action, _logger);
        _dirty = true;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
