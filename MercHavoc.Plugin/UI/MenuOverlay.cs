using System;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The main game menu's IMGUI overlay, drawn on a hidden persistent GameObject. In vanilla play it adds only a
///     "Title screen" button. In merc mode it adds a status bar over the game's header, after the tab toggles: the
///     outfit's name, date and funds and the next event on its timeline, with a "Title screen" button, disabled while a
///     modal screen covers the tabs (<see cref="MenuTabs.Blocked" />, the after-action report). A failed button
///     action shows in a line under the button. An outfit that has ended gets a window over the menu's tabs, which stay
///     drawn but take no input, showing how it ended, its latest ledger entries and only the way back to the title screen.
/// </summary>
internal sealed class MenuOverlay : MonoBehaviour
{
    private static readonly Rect VanillaButtonArea = new(1140, 22, 250, 56);
    private const float WindowWidth = 1040f;
    private const float WindowHeight = 760f;
    private const float BarWidth = 1000f;
    private const float BarMargin = 30f;
    private const float BarBottom = 72f;
    private const float BarGap = 12f;
    private const float TitleButtonWidth = 150f;
    private const int EndedLedgerEntries = 10;
    private const float FailureWidth = 600f;

    private readonly UguiInputBlock _inputBlock = new();
    private ILogger _logger = null!;
    private Action? _pending;
    private string? _failure;
    private bool _blocking;

    // The running outfit's company while in the main game menu in merc mode, else null.
    private static Company? MenuCompany => SessionFlow.InHub && MercMode.State.IsActive ? ActiveOutfit.Company : null;

    public static void Create(ILogger logger)
    {
        var host = new GameObject("MercHavoc.MenuOverlay") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<MenuOverlay>()._logger = logger;
    }

    private void Update()
    {
        // The scene's event system may not exist yet when the menu loads, so the block is renewed every frame.
        if (MenuCompany is { HasEnded: true })
        {
            _inputBlock.Suspend();
            _blocking = true;
        }
        else if (_blocking)
        {
            _inputBlock.Resume();
            _blocking = false;
            _failure = null;
        }
    }

    private void OnGUI()
    {
        if (!SessionFlow.InHub)
        {
            _failure = null;
            return;
        }

        var (style, screenWidth) = MenuStyle.Begin();
        var company = MenuCompany;
        if (company == null)
        {
            GUILayout.BeginArea(VanillaButtonArea);
            if (MenuButton.Draw("Title screen", style.Button, GUILayout.ExpandHeight(true)))
                _pending = SessionFlow.ReturnToTitle;
            GUILayout.EndArea();
            DrawFailure(style, VanillaButtonArea.xMax, VanillaButtonArea.yMax);
        }
        else
        {
            DrawBar(style, screenWidth, company);
            if (company.HasEnded)
                DrawEnded(style, screenWidth, company);
            else
                DrawFailure(style, screenWidth - BarMargin, BarBottom);
        }

        RunPending();
    }

    private void DrawBar(MenuStyle style, float screenWidth, Company company)
    {
        // The bar starts after the menu's tab toggles, so it never covers them.
        var left = screenWidth - BarMargin - BarWidth;
        if (MenuTabs.HeaderEnd is { } headerEnd)
            left = Mathf.Max(left, headerEnd * MenuStyle.ReferenceHeight / Screen.height + BarGap);
        var area = new Rect(left, BarBottom - 48, screenWidth - BarMargin - left, 48);
        var textWidth = Mathf.Max(0f, area.width - TitleButtonWidth - BarGap);
        var status = company.End is { } end ? Slot.Describe(end) : MercText.Date(company.Date);
        GUILayout.BeginArea(area);
        GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
        GUILayout.BeginVertical(GUILayout.Width(textWidth));
        GUILayout.Label($"{ActiveOutfit.Name}  |  {status}  |  {MercText.Scrip(company.Funds)}", style.BarLine, GUILayout.Width(textWidth), GUILayout.Height(24));
        GUILayout.Label(company.HasEnded ? "" : NextEvent(company) ?? "", style.BarLine, GUILayout.Width(textWidth), GUILayout.Height(24));
        GUILayout.EndVertical();
        GUILayout.Space(BarGap);
        GUI.enabled = !MenuTabs.Blocked;
        if (MenuButton.Draw("Title screen", style.Button, GUILayout.Width(TitleButtonWidth), GUILayout.ExpandHeight(true)))
            _pending = SessionFlow.ReturnToTitle;
        GUI.enabled = true;
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    // The failed action's message right-aligned under the button ending at right, bottom.
    private void DrawFailure(MenuStyle style, float right, float bottom)
    {
        if (_failure == null)
            return;
        var content = new GUIContent(_failure);
        GUI.Label(new Rect(right - FailureWidth, bottom + 4, FailureWidth, style.Error.CalcHeight(content, FailureWidth)), content, style.Error);
    }

    // "Next: Refit of #1 Creaker done, in 2 days", or null without economy rates.
    private static string? NextEvent(Company company)
    {
        if (EconomyRates.Upkeep is not { } upkeep)
            return null;
        var next = company.Upcoming(upkeep)[0];
        return $"Next: {MercText.Event(company, next, false)}, {MercText.DaysLeft(company.Date, next.Date)}";
    }

    private void DrawEnded(MenuStyle style, float screenWidth, Company company)
    {
        GUILayout.BeginArea(MenuStyle.Centered(screenWidth, WindowWidth, WindowHeight), style.Panel);
        GUILayout.Label(ActiveOutfit.Name, style.Title);
        GUILayout.Space(8);
        var end = company.End!;
        var reason = end.Reason == OutfitEndReason.Bankrupt ? "went bankrupt" : "was retired";
        GUILayout.Label($"The outfit {reason} on {MercText.Date(end.Date)} with {MercText.Scrip(company.Funds)}.", style.Error);
        GUILayout.Label("An ended outfit can't be played on. It stays listed on the title screen.", style.Label);
        if (_failure != null)
            GUILayout.Label(_failure, style.Error);
        GUILayout.Space(12);
        GUILayout.Label("Last ledger entries", style.Heading);
        foreach (var entry in company.Ledger.Recent(EndedLedgerEntries))
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(MercText.Day(entry.Date), style.Note, GUILayout.Width(90));
            GUILayout.Label(MercText.Signed(entry.Amount), entry.Amount < 0 ? style.Expense : style.Income, GUILayout.Width(120));
            GUILayout.Space(16);
            GUILayout.Label(entry.Description, style.Label);
            GUILayout.EndHorizontal();
        }

        GUILayout.FlexibleSpace();
        if (MenuButton.Draw("Title screen", style.Button, GUILayout.Height(48)))
            _pending = SessionFlow.ReturnToTitle;
        GUILayout.EndArea();
    }

    // Runs the pressed button's action after the frame's GUI is drawn, so it can't change the layout between its layout
    // and draw passes. Its failure replaces the last one.
    private void RunPending()
    {
        var action = _pending;
        _pending = null;
        if (action != null)
            _failure = MenuAction.Run(action, _logger);
    }
}
