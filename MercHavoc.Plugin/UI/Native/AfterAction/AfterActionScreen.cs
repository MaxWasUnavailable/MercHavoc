using System;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Debriefs;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native.AfterAction;

/// <summary>
///     The after-action report: a <see cref="ModalScreen" /> over the main game menu, opened on every arrival there while
///     the outfit's debrief is open, so it follows each contract and comes back after a restart until it is resolved.
///     Escape and Back do nothing while it shows. Its page is the <see cref="AfterActionPage" />, and it closes once the
///     debrief is closed. A page that fails to build is replaced by a notice with "Continue", which closes the debrief
///     without picks; a screen that can't open or build at all leaves the menu usable, and the open debrief is closed with
///     <c>merc debrief close</c> (<see cref="Unavailable" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
internal sealed class AfterActionScreen : ModalScreen
{
    internal const string FeatureName = "After-action report";
    private const float ActionWidth = 420f;
    private const string PageFailed = "The after-action report failed to build; see the log. Continue closes it without claiming salvage.";
    private static readonly Vector2 WindowMin = new(0.06f, 0.05f);
    private static readonly Vector2 WindowMax = new(0.94f, 0.9f);

    private static ILogger _logger = null!;
    private static AfterActionScreen? _open;
    private static string? _failure;
    private static string? _warnedContract;

    private AfterActionPage _page = null!;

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

        MenuTabs.Installed += Show;
    }

    /// <summary>
    ///     Why the after-action report of <paramref name="debrief" /> can't be shown in the menu now, or null when it can.
    ///     The first time for a contract it is logged with the way to close the debrief from the debug channel.
    /// </summary>
    internal static string? Unavailable(Debrief debrief)
    {
        var reason = !Features.IsEnabled(typeof(AfterActionScreen)) ? $"feature '{FeatureName}' is disabled"
            : !MenuTabs.IsInstalled ? "the merc menu tabs are not installed"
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
        ActiveOutfit.Company is { HasEnded: false, Debrief: { Closed: false } debrief } ? debrief : null;

    // Opens the report over the freshly installed tabs while the debrief is open; a failure leaves the menu usable.
    private static void Show()
    {
        _failure = null;
        if (OpenDebrief() is not { } debrief)
            return;

        try
        {
            _open = Open<AfterActionScreen>("MercHavoc.AfterAction", WindowMin, WindowMax, _logger,
                screen => screen._page = new AfterActionPage(debrief, _logger));
        }
        catch (Exception e)
        {
            _open = null;
            Fail($"it failed to open ({e.Message})", debrief, e);
            return;
        }

        _logger.Info($"Opened the after-action report of contract '{debrief.ContractName}'");
    }

    private static void Fail(string reason, Debrief debrief, Exception e)
    {
        _failure = reason;
        _logger.Error($"The after-action report of contract '{debrief.ContractName}' {reason}", e);
        Unavailable(debrief);
    }

    protected override void Build(PageContext context) => _page.Build(context);

    protected override void BuildFallback(RectTransform root)
    {
        var column = NativeWidgets.Column(root);
        NativeWidgets.Label(column, PageFailed, NativeWidgets.RefusalColor);
        NativeWidgets.Layout(NativeWidgets.Button(NativeWidgets.Row(column, expandWidth: false), "Continue",
            () => Run(() => OutfitDebrief.Close([])))).preferredWidth = ActionWidth;
    }

    protected override void LateUpdate()
    {
        if (OpenDebrief()?.ContractId != _page.ContractId)
        {
            Close();
            return;
        }

        base.LateUpdate();
    }

    protected override void OnBuildFailed(Exception e)
    {
        if (OpenDebrief() is { } debrief)
            Fail($"failed to build ({e.Message})", debrief, e);
        else
            base.OnBuildFailed(e);
    }

    protected override void OnClosed()
    {
        if (_open == this)
            _open = null;
        _logger.Info($"Closed the after-action report of contract {_page.ContractId}");
    }
}
