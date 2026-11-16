using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>
///     The main game menu's IMGUI overlay, drawn on a hidden persistent GameObject. In vanilla play it adds only a
///     "Title screen" button. In merc mode it adds a bar over the game's header with the outfit's name, date and funds,
///     a "Hub" button and the "Title screen" button, and under it the next event on the outfit's timeline. Notices for
///     the player (<see cref="Notify" />) show under the bar. The hub is a window with a tab per registered
///     <see cref="IHubTab" />; while it is open the vanilla menu behind it takes no input, and closing it hands the
///     strategic map back. An open debrief opens the hub on its tab once per contract; otherwise the hub opens on the
///     tab it showed last, or on Contracts instead of a debrief that is no longer open. An outfit that has ended keeps
///     the hub open, showing how it ended, its latest ledger entries and only the way back to the title screen.
/// </summary>
internal sealed class HubMenu : MonoBehaviour
{
    private const float WindowWidth = 1040f;
    private const float WindowHeight = 760f;
    private static readonly Rect VanillaButtonArea = new(1140, 22, 250, 56);
    private const float BarWidth = 1000f;
    private const float BarMargin = 30f;
    private const float BarGap = 12f;
    private const float HubButtonWidth = 120f;
    private const float TitleButtonWidth = 150f;
    private const float BarMessageWidth = 800f;
    private const int EndedLedgerEntries = 10;

    private readonly UguiInputBlock _inputBlock = new();
    private readonly HashSet<IHubTab> _failedTabs = [];
    private ILogger _logger = null!;
    private IHubTab? _selected;
    private string? _message;
    private Action? _pending;
    private Vector2 _scroll;
    private string? _debriefShown;
    private bool _tabEntered;

    /// <summary>The running overlay, for debug commands.</summary>
    public static HubMenu? Instance { get; private set; }

    /// <summary>True while the hub window is open.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>The tab the hub shows, or null if there are no tabs.</summary>
    public IHubTab? SelectedTab => _selected ??= DefaultTab(HubCompany);

    // The running outfit's company while in the main game menu in merc mode, else null.
    private static Company? HubCompany => SessionFlow.InHub && MercMode.State.IsActive ? ActiveOutfit.Company : null;

    public static void Create(ILogger logger)
    {
        var host = new GameObject("MercHavoc.HubMenu") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        Instance = host.AddComponent<HubMenu>();
        Instance._logger = logger;
    }

    /// <summary>
    ///     Opens the hub on the tab titled <paramref name="tabTitle" />, or for null on the current tab, unless that is a
    ///     debrief that is no longer open.
    /// </summary>
    /// <exception cref="InvalidOperationException">Not in merc mode's main game menu, or there is no such tab.</exception>
    public void Open(string? tabTitle = null)
    {
        var company = HubCompany ?? throw new InvalidOperationException("The hub only opens in the main game menu while an outfit is being played.");
        if (tabTitle != null)
            _selected = HubTabs.Find(tabTitle) ?? throw new InvalidOperationException(
                $"There is no hub tab '{tabTitle}'; tabs: {string.Join(", ", HubTabs.All.Select(t => t.Title))}.");
        else if (_selected == null || _selected.Title == DebriefTab.TabTitle)
            _selected = DefaultTab(company);

        IsOpen = true;
        _tabEntered = true;
        _inputBlock.Suspend();
    }

    // The tab to show without a choice: the debrief while one is open, else the contracts, else the first tab.
    private static IHubTab? DefaultTab(Company? company) =>
        HubTabs.Find(company?.Debrief is { Closed: false } ? DebriefTab.TabTitle : ContractsTab.TabTitle) ?? HubTabs.All.FirstOrDefault();

    /// <summary>Shows <paramref name="message" /> to the player under the bar, or in the hub while it is open, until the next action.</summary>
    public void Notify(string message) => _message = message;

    /// <summary>Closes the hub. An outfit that has ended reopens it on the next frame.</summary>
    public void Close()
    {
        IsOpen = false;
        _message = null;
        _scroll = Vector2.zero;
        _inputBlock.Resume();
    }

    private void Update()
    {
        var company = HubCompany;
        if (company == null)
        {
            if (IsOpen)
                Close();
            return;
        }

        if (company.HasEnded && !IsOpen)
            Open();
        else if (company.Debrief is { Closed: false } debrief && debrief.ContractId != _debriefShown && HubTabs.Find(DebriefTab.TabTitle) != null)
        {
            _debriefShown = debrief.ContractId;
            Open(DebriefTab.TabTitle);
        }

        // The scene's event system may not exist yet when the hub opens.
        if (IsOpen)
            _inputBlock.Suspend();
    }

    private void OnGUI()
    {
        if (!SessionFlow.InHub)
            return;

        var (style, screenWidth) = MenuStyle.Begin();
        var company = HubCompany;
        if (company == null)
        {
            DrawVanillaButton(style);
            return;
        }

        DrawBar(style, screenWidth, company);
        if (IsOpen)
        {
            GUILayout.BeginArea(MenuStyle.Centered(screenWidth, WindowWidth, WindowHeight), style.Panel);
            if (company.HasEnded)
                DrawEnded(style, company);
            else
                DrawWindow(style, company);
            GUILayout.EndArea();
        }

        RunPending();
    }

    private void DrawVanillaButton(MenuStyle style)
    {
        GUILayout.BeginArea(VanillaButtonArea);
        if (MenuButton.Draw("Title screen", style.Button, GUILayout.ExpandHeight(true)))
            Defer(SessionFlow.ReturnToTitle);
        GUILayout.EndArea();
        DrawBarMessage(style, VanillaButtonArea.x, VanillaButtonArea.yMax);
        RunPending();
    }

    private void DrawBar(MenuStyle style, float screenWidth, Company company)
    {
        // The bar starts after the menu's tab toggles, so it never covers them.
        var left = screenWidth - BarMargin - BarWidth;
        if (MenuTabs.HeaderEnd is { } headerEnd)
            left = Mathf.Max(left, headerEnd * MenuStyle.ReferenceHeight / Screen.height + BarGap);
        var area = new Rect(left, 24, screenWidth - BarMargin - left, 48);
        var buttonsWidth = (company.HasEnded ? 0 : HubButtonWidth) + TitleButtonWidth + BarGap;
        var textWidth = Mathf.Max(0f, area.width - buttonsWidth);
        var status = company.End is { } end ? Slot.Describe(end) : HubText.Date(company.Date);
        GUILayout.BeginArea(area);
        GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
        GUILayout.BeginVertical(GUILayout.Width(textWidth));
        GUILayout.Label($"{ActiveOutfit.Name}  |  {status}  |  {HubText.Scrip(company.Funds)}", style.BarLine, GUILayout.Width(textWidth), GUILayout.Height(24));
        GUILayout.Label(company.HasEnded ? "" : NextEvent(company) ?? "", style.BarLine, GUILayout.Width(textWidth), GUILayout.Height(24));
        GUILayout.EndVertical();
        GUILayout.Space(BarGap);
        if (!company.HasEnded && MenuButton.Draw(IsOpen ? "Close hub" : "Hub", style.Button, GUILayout.Width(HubButtonWidth), GUILayout.ExpandHeight(true)))
            Defer(() =>
            {
                if (IsOpen)
                    Close();
                else
                    Open();
            });
        if (MenuButton.Draw("Title screen", style.Button, GUILayout.Width(TitleButtonWidth), GUILayout.ExpandHeight(true)))
            Defer(SessionFlow.ReturnToTitle);
        GUILayout.EndHorizontal();
        GUILayout.EndArea();

        if (!IsOpen)
            DrawBarMessage(style, screenWidth - BarMargin - BarMessageWidth, area.yMax);
    }

    // "Next: Refit of #1 Creaker done, in 2 days", or null without economy rates.
    private static string? NextEvent(Company company)
    {
        if (EconomyRates.Upkeep is not { } upkeep)
            return null;
        var next = company.Upcoming(upkeep)[0];
        return $"Next: {HubText.Event(company, next, false)}, {HubText.DaysLeft(company.Date, next.Date)}";
    }

    private void DrawBarMessage(MenuStyle style, float x, float y)
    {
        if (_message == null)
            return;
        var content = new GUIContent(_message);
        GUI.Label(new Rect(x, y + 4, BarMessageWidth, style.BarNotice.CalcHeight(content, BarMessageWidth)), content, style.BarNotice);
    }

    private void DrawWindow(MenuStyle style, Company company)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(ActiveOutfit.Name, style.Title, GUILayout.Height(40));
        GUILayout.FlexibleSpace();
        GUILayout.Label($"{HubText.Date(company.Date)}  |  {HubText.Scrip(company.Funds)}", style.Inline, GUILayout.Height(40));
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        foreach (var tab in HubTabs.All)
            if (MenuButton.Draw(tab.Title, tab == SelectedTab ? style.SelectedTab : style.Button, GUILayout.Height(40), GUILayout.MinWidth(140)))
                Defer(() => Select(tab));
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();

        if (_message != null)
            GUILayout.Label(_message, style.Error);

        GUILayout.Space(8);
        _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
        DrawSelectedTab(style, company);
        GUILayout.EndScrollView();

        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        if (MenuButton.Draw("Close", style.Button, GUILayout.Width(160), GUILayout.Height(40)))
            Defer(Close);
        GUILayout.EndHorizontal();
    }

    private void DrawSelectedTab(MenuStyle style, Company company)
    {
        var tab = SelectedTab;
        if (tab == null)
        {
            GUILayout.Label("Nothing to show yet.", style.Note);
            return;
        }

        if (_failedTabs.Contains(tab))
        {
            GUILayout.Label($"The {tab.Title} tab failed; see the log.", style.Error);
            return;
        }

        try
        {
            tab.Draw(new HubContext(company, style, Defer, _tabEntered));
            _tabEntered = false;
        }
        catch (Exception e) when (e is not ExitGUIException)
        {
            _failedTabs.Add(tab);
            _logger.Error($"Hub tab '{tab.Title}' failed to draw; it is disabled for this session", e);
        }
    }

    private void DrawEnded(MenuStyle style, Company company)
    {
        GUILayout.Label(ActiveOutfit.Name, style.Title);
        GUILayout.Space(8);
        var end = company.End!;
        var reason = end.Reason == OutfitEndReason.Bankrupt ? "went bankrupt" : "was retired";
        GUILayout.Label($"The outfit {reason} on {HubText.Date(end.Date)} with {HubText.Scrip(company.Funds)}.", style.Error);
        GUILayout.Label("An ended outfit can't be played on. It stays listed on the title screen.", style.Label);
        if (_message != null)
            GUILayout.Label(_message, style.Error);
        GUILayout.Space(12);
        GUILayout.Label("Last ledger entries", style.Heading);
        LedgerTab.DrawEntries(style, company, EndedLedgerEntries);
        GUILayout.FlexibleSpace();
        if (MenuButton.Draw("Title screen", style.Button, GUILayout.Height(48)))
            Defer(SessionFlow.ReturnToTitle);
    }

    private void Select(IHubTab tab)
    {
        _selected = tab;
        _tabEntered = true;
        _message = null;
        _scroll = Vector2.zero;
    }

    // Actions run after the frame's GUI is drawn, so they can't change the layout between its layout and draw passes.
    private void Defer(Action action) => _pending = action;

    // Clears the message, then runs the pending action, which may notify the player; a failure replaces its notice.
    private void RunPending()
    {
        var action = _pending;
        _pending = null;
        if (action == null)
            return;
        _message = null;
        if (MenuAction.Run(action, _logger) is { } failure)
            _message = failure;
    }
}
