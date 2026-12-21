using System;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Hub;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The ended outfit's popup: a <see cref="ModalScreen" /> over the main game menu, opened once the running outfit is
///     bankrupt or retired and no other screen shows, so an ended outfit can't start missions or change anything. It shows
///     how and when the outfit ended, its latest ledger entries and only "Title Screen"; Escape and Back do nothing, and a
///     failure of the way back shows on its refusal line. A persistent hidden watcher opens it.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
internal sealed class EndedOutfitScreen : ModalScreen
{
    internal const string FeatureName = "Ended outfit";
    private const int RecentEntries = 10;
    private const float DayWidth = 80f;
    private const float AmountWidth = 110f;
    private const float ActionWidth = 320f;
    private const string PageFailed = "The ended outfit's page failed to build; see the log.";
    private static readonly Vector2 WindowMin = new(0.25f, 0.15f);
    private static readonly Vector2 WindowMax = new(0.75f, 0.85f);

    private static ILogger _logger = null!;
    private static EndedOutfitScreen? _open;
    private static string? _failure;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("ended-outfit", () => _open != null ? "open" : _failure ?? "closed");
        if (!Features.IsEnabled(typeof(EndedOutfitScreen)))
        {
            logger.Warn($"Feature '{FeatureName}' is unavailable; an ended outfit's menu takes no popup, and its actions are refused");
            return;
        }

        MenuTabs.Installed += () => _failure = null;
        var host = new GameObject("MercHavoc.EndedOutfitWatch") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<Watch>();
    }

    // Opens the popup over the menu's tabs while the running outfit has ended; one that fails is tried again in the next
    // menu.
    private static void ShowIfEnded()
    {
        if (_open != null || _failure != null || ActiveOutfit.Company is not { HasEnded: true } || !MenuTabs.IsInstalled || AnyOpen)
            return;

        try
        {
            _open = Open<EndedOutfitScreen>("MercHavoc.EndedOutfit", WindowMin, WindowMax, _logger, _ => { });
            _logger.Info($"Opened the ended outfit's popup of '{ActiveOutfit.Name}'");
        }
        catch (Exception e)
        {
            _open = null;
            _failure = $"failed to open ({e.Message})";
            _logger.Error("The ended outfit's popup failed to open; leave with the escape menu's Exit to Title", e);
        }
    }

    protected override void Build(PageContext context)
    {
        var company = context.Company;
        var column = NativeWidgets.Column(context.Root);
        NativeWidgets.Header(column, ActiveOutfit.Name ?? "Outfit");
        NativeWidgets.Label(column, Slot.Describe(company.End!), company.End!.Reason == OutfitEndReason.Bankrupt ? NativeWidgets.RefusalColor : null);
        NativeWidgets.Spacer(column, 8f);
        NativeWidgets.SubHeader(column, "Recent Entries");
        var list = NativeWidgets.ScrollList(column);
        foreach (var entry in company.Ledger.Recent(RecentEntries))
            HubRows.Line(list, entry.Description, null,
                new HubRows.Cell(MercText.Day(entry.Date), DayWidth, NativeWidgets.MutedColor),
                new HubRows.Cell(MercText.Signed(entry.Amount), AmountWidth, HubRows.AmountColor(entry.Amount), true));
        TitleScreenButton(column);
    }

    protected override void BuildFallback(RectTransform root)
    {
        var column = NativeWidgets.Column(root);
        NativeWidgets.Label(column, PageFailed, NativeWidgets.RefusalColor);
        TitleScreenButton(column);
    }

    protected override void OnBuildFailed(Exception e)
    {
        _failure = $"failed to build ({e.Message})";
        _logger.Error("The ended outfit's popup failed to build; leave with the escape menu's Exit to Title", e);
    }

    protected override void OnClosed()
    {
        if (_open == this)
            _open = null;
    }

    private void OnDisable()
    {
        if (_open == this)
            _open = null;
    }

    private void TitleScreenButton(Transform column) =>
        NativeWidgets.Layout(NativeWidgets.Button(NativeWidgets.Row(column, expandWidth: false), "Title Screen",
            () => Run(SessionFlow.ReturnToTitle))).preferredWidth = ActionWidth;

    private sealed class Watch : MonoBehaviour
    {
        private void Update() => ShowIfEnded();
    }
}
