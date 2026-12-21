using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The title screen's game menu: Continue loads the most recently played outfit, New Game opens the founding
///     window (starting scenario, settings and name) and Load Game the outfit list (continue, retire, delete). Founding with a
///     scenario that has picks shows the outfit's start (funds, units and stock) before the outfit starts. The windows are IMGUI drawn on a hidden
///     persistent GameObject; a failed Continue shows in a notice window.
/// </summary>
[Feature(FeatureName)]
internal sealed class TitleMenu : MonoBehaviour
{
    /// <summary>The self-check feature of the title screen's buttons.</summary>
    public const string FeatureName = "Title screen";

    private readonly UguiInputBlock _inputBlock = new();
    private ILogger _logger = null!;
    private Button? _continueButton;
    private Window _window;
    private IReadOnlyList<Slot> _slots = [];
    private string _newName = "";
    private string? _scenarioId;
    private OutfitSettings _settings = new();
    private FoundedOutfit? _founded;
    private (SlotId Slot, SlotAction Action)? _pendingConfirm;
    private string? _message;
    private Action? _pending;
    private Vector2 _scroll;
    private bool _warmUp;

    private static TitleMenu? _instance;

    public static void Create(ILogger logger)
    {
        var host = new GameObject("MercHavoc.TitleMenu") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        _instance = host.AddComponent<TitleMenu>();
        _instance._logger = logger;
        SessionFlow.SlotsChanged += _instance.RefreshSlots;
    }

    /// <summary>Takes over the title screen's button panel <paramref name="panel" />.</summary>
    public static void Install(OpeningScreenButtonPanel panel)
    {
        var menu = _instance != null ? _instance : throw new InvalidOperationException("The title menu isn't running.");
        menu._continueButton = TitleButtons.TakeOver(panel, menu.ContinueLatest, () => menu.Open(Window.NewGame), () => menu.Open(Window.LoadGame));
        menu.RefreshSlots();
        menu.WarmUp();
    }

    /// <summary>
    ///     Founds an outfit with <paramref name="settings" /> as the New Game window's "Found Outfit" does: one of a scenario
    ///     without picks starts at once, one with picks first shows its start in the "Outfit Founded" window.
    /// </summary>
    public static FoundedOutfit FoundOutfit(string name, string? scenarioId, OutfitSettings settings)
    {
        var menu = _instance != null ? _instance : throw new InvalidOperationException("The title menu isn't running.");
        var founded = SessionFlow.Found(name, scenarioId, settings);
        if (!founded.Scenario.HasPicks)
        {
            SessionFlow.Continue(founded.Slot.Id);
            return founded;
        }

        menu.Open(Window.Founded);
        menu._founded = founded;
        return founded;
    }

    // Works out the scenarios the New Game window offers and lays the window out once, unseen, as the title screen
    // starts, so its first opening does neither.
    private void WarmUp()
    {
        try
        {
            _scenarioId = StartingScenarios.Offered.FirstOrDefault()?.Id;
            _warmUp = true;
        }
        catch (Exception e)
        {
            _logger.Error("Could not work out the starting scenarios ahead", e);
        }
    }

    private void Update()
    {
        if (_window != Window.None && !SessionFlow.OnTitleScreen)
            Close();
    }

    private void ContinueLatest()
    {
        _message = MenuAction.Run(() => SessionFlow.ContinueLatest(), _logger);
        if (_message != null)
            Open(Window.Notice, _message);
    }

    private void Open(Window window, string? message = null)
    {
        _window = window;
        _message = message;
        _pendingConfirm = null;
        _newName = "";
        _scroll = Vector2.zero;
        _scenarioId = StartingScenarios.Offered.FirstOrDefault()?.Id;
        _settings = OutfitSettingsContent.Catalog.Defaults();
        RefreshSlots();
        _inputBlock.Suspend();
    }

    private void Close()
    {
        _window = Window.None;
        _pendingConfirm = null;
        _message = null;
        _inputBlock.Resume();
    }

    // Lists the outfits for the Load Game window and enables Continue only when there is an outfit to continue.
    private void RefreshSlots()
    {
        try
        {
            _slots = SessionFlow.Slots();
        }
        catch (Exception e)
        {
            _slots = [];
            _message = $"Could not list outfits: {e.Message}";
            _logger.Error("Could not list outfit slots", e);
        }

        if (_continueButton != null)
            _continueButton.interactable = Slot.ToContinue(_slots) != null;
    }

    private void OnGUI()
    {
        if (_warmUp && _window == Window.None)
        {
            try
            {
                DrawUnseen();
            }
            catch (Exception e) when (e is not ExitGUIException)
            {
                _warmUp = false;
                GUI.color = Color.white;
                _logger.Error("Could not lay out the New Game window ahead", e);
            }

            return;
        }

        if (_window == Window.None || !SessionFlow.OnTitleScreen)
            return;

        var (style, screenWidth) = MenuStyle.Begin();
        GUILayout.BeginArea(MenuStyle.Centered(screenWidth, 720, _window == Window.Notice ? 240 : 640), style.Panel);
        switch (_window)
        {
            case Window.NewGame:
                DrawNewGame(style);
                break;
            case Window.LoadGame:
                DrawLoadGame(style);
                break;
            case Window.Founded:
                DrawFounded(style);
                break;
            default:
                DrawNotice(style);
                break;
        }

        GUILayout.EndArea();
        RunPending();
    }

    // The New Game window, transparent and off the screen; its first layout is the slow one.
    private void DrawUnseen()
    {
        var (style, screenWidth) = MenuStyle.Begin();
        GUI.color = Color.clear;
        GUILayout.BeginArea(new Rect(-2f * screenWidth, 0f, 720f, 640f), style.Panel);
        DrawNewGame(style);
        GUILayout.EndArea();
        GUI.color = Color.white;
        _pending = null;
        if (Event.current.type == EventType.Repaint)
            _warmUp = false;
    }

    private void DrawNewGame(MenuStyle style)
    {
        GUILayout.Label("New Game", style.Title);
        if (_message != null)
            GUILayout.Label(_message, style.Error);

        GUILayout.Space(8);
        GUILayout.Label("Starting Scenario", style.Label);
        if (StartingScenarios.LoadProblem != null)
            GUILayout.Label(StartingScenarios.LoadProblem, style.Error);
        _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
        foreach (var scenario in StartingScenarios.Offered)
        {
            var selected = scenario.Id == _scenarioId;
            if (MenuButton.Draw(scenario.Name, selected ? style.SelectedTab : style.Button, GUILayout.Height(40)))
                Defer(() => _scenarioId = scenario.Id);
            if (selected)
                GUILayout.Label(scenario.Blurb, style.Note);
        }

        GUILayout.EndScrollView();

        DrawSettings(style);

        GUILayout.Space(8);
        GUILayout.Label("Outfit Name", style.Label);
        GUILayout.BeginHorizontal();
        _newName = GUILayout.TextField(_newName, OutfitName.MaxLength, style.Field, GUILayout.Height(40));
        GUI.enabled = _scenarioId != null;
        if (MenuButton.Draw("Found Outfit", style.Button, GUILayout.Width(180), GUILayout.Height(40)))
            Run(() => FoundOutfit(_newName, _scenarioId, _settings));
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        GUILayout.Space(8);
        if (MenuButton.Draw("Back", style.Button, GUILayout.Height(40)))
            Defer(Close);
    }

    // A row per outfit setting: its label and value, stepped down and up by its buttons.
    private void DrawSettings(MenuStyle style)
    {
        var catalog = OutfitSettingsContent.Catalog;
        if (catalog.Definitions.Count == 0)
            return;

        GUILayout.Space(8);
        GUILayout.Label("Settings", style.Label);
        foreach (var setting in catalog.Definitions)
        {
            var value = _settings.Text(setting.Id) ?? setting.Default;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{setting.Label}: {setting.Describe(value)}", style.Note, GUILayout.ExpandWidth(true));
            if (MenuButton.Draw("-", style.Button, GUILayout.Width(48), GUILayout.Height(32)))
                Defer(() => catalog.Set(_settings, setting.Id, setting.Next(value, -1)));
            if (MenuButton.Draw("+", style.Button, GUILayout.Width(48), GUILayout.Height(32)))
                Defer(() => catalog.Set(_settings, setting.Id, setting.Next(value)));
            GUILayout.EndHorizontal();
        }
    }

    private void DrawFounded(MenuStyle style)
    {
        GUILayout.Label("Outfit Founded", style.Title);
        if (_message != null)
            GUILayout.Label(_message, style.Error);
        if (_founded is not { } founded)
            return;

        GUILayout.Space(8);
        _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
        GUILayout.Label("Funds", style.Label);
        GUILayout.Label(MercText.Scrip(founded.Scenario.StartingFunds), style.Note);
        DrawList(style, "Units", founded.Units);
        DrawList(style, "Stock", founded.Stock);
        GUILayout.EndScrollView();

        GUILayout.Space(8);
        if (MenuButton.Draw("Start", style.Button, GUILayout.Height(40)))
            Run(() => SessionFlow.Continue(founded.Slot.Id));
        if (MenuButton.Draw("Back", style.Button, GUILayout.Height(40)))
            Defer(Close);
    }

    private static void DrawList(MenuStyle style, string title, IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
            return;

        GUILayout.Space(8);
        GUILayout.Label(title, style.Label);
        foreach (var line in lines)
            GUILayout.Label(line, style.Note);
    }

    private void DrawLoadGame(MenuStyle style)
    {
        GUILayout.Label("Load Game", style.Title);
        if (_message != null)
            GUILayout.Label(_message, style.Error);

        GUILayout.Space(8);
        GUILayout.Label(_slots.Count == 0 ? "No outfits yet." : "Outfits", style.Label);
        _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
        foreach (var slot in _slots)
            DrawSlot(style, slot);
        GUILayout.EndScrollView();

        if (MenuButton.Draw("Back", style.Button, GUILayout.Height(40)))
            Defer(Close);
    }

    private void DrawNotice(MenuStyle style)
    {
        GUILayout.Label("Continue", style.Title);
        GUILayout.Label(_message ?? "", style.Error);
        GUILayout.FlexibleSpace();
        if (MenuButton.Draw("Close", style.Button, GUILayout.Height(40)))
            Defer(Close);
    }

    private void DrawSlot(MenuStyle style, Slot slot)
    {
        GUILayout.BeginHorizontal(GUI.skin.box);
        GUILayout.Label($"{slot.Metadata.Name}\n{slot.Status}\nLast played {slot.Metadata.LastPlayedUtc.ToLocalTime():yyyy-MM-dd HH:mm}", style.Label);
        if (_pendingConfirm is { } pending && pending.Slot == slot.Id)
        {
            var retire = pending.Action == SlotAction.Retire;
            if (MenuButton.Draw(retire ? "Confirm Retire" : "Confirm Delete", style.Button, GUILayout.Width(180), GUILayout.Height(48)))
                Run(() =>
                {
                    if (retire)
                        SessionFlow.Retire(slot.Id);
                    else
                        SessionFlow.Delete(slot.Id);
                    _pendingConfirm = null;
                });
            if (MenuButton.Draw("Keep", style.Button, GUILayout.Width(100), GUILayout.Height(48)))
                Defer(() => _pendingConfirm = null);
        }
        else
        {
            if (slot.CanContinue)
            {
                if (MenuButton.Draw("Continue", style.Button, GUILayout.Width(140), GUILayout.Height(48)))
                    Run(() => SessionFlow.Continue(slot.Id));
                if (MenuButton.Draw("Retire", style.Button, GUILayout.Width(100), GUILayout.Height(48)))
                    Defer(() => _pendingConfirm = (slot.Id, SlotAction.Retire));
            }

            if (MenuButton.Draw("Delete", style.Button, GUILayout.Width(100), GUILayout.Height(48)))
                Defer(() => _pendingConfirm = (slot.Id, SlotAction.Delete));
        }

        GUILayout.EndHorizontal();
    }

    // Actions run after the frame's GUI is drawn, so they can't change the layout between its layout and draw passes.
    private void Defer(Action action) => _pending = action;

    private void Run(Action action) => Defer(() => _message = MenuAction.Run(action, _logger));

    private void RunPending()
    {
        var action = _pending;
        _pending = null;
        action?.Invoke();
    }

    private enum Window
    {
        None,
        NewGame,
        LoadGame,
        Founded,
        Notice
    }

    private enum SlotAction
    {
        Delete,
        Retire
    }
}
