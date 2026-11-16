using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Saves;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The title screen's merc-mode entry and its slot picker (new, continue, retire, delete). IMGUI drawn on a hidden
///     persistent GameObject.
/// </summary>
internal sealed class MercModeMenu : MonoBehaviour
{
    private readonly UguiInputBlock _inputBlock = new();
    private ILogger _logger = null!;
    private Button? _entryButton;
    private bool _pickerOpen;
    private IReadOnlyList<Slot> _slots = [];
    private string _newName = "";
    private (SlotId Slot, SlotAction Action)? _pendingConfirm;
    private string? _message;
    private Action? _pending;
    private Vector2 _scroll;

    /// <summary>The running menu, for debug commands.</summary>
    public static MercModeMenu? Instance { get; private set; }

    public static void Create(ILogger logger)
    {
        var host = new GameObject("MercHavoc.MercModeMenu") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        Instance = host.AddComponent<MercModeMenu>();
        Instance._logger = logger;
    }

    /// <summary>Clicks the title screen entry button; returns false if it isn't there.</summary>
    public bool ClickEntry()
    {
        if (_entryButton == null)
            return false;

        _entryButton.onClick.Invoke();
        return true;
    }

    public void ClosePicker()
    {
        _pickerOpen = false;
        _pendingConfirm = null;
        _message = null;
        _inputBlock.Resume();
    }

    private void Update()
    {
        if (!SessionFlow.OnTitleScreen)
        {
            if (_pickerOpen)
                ClosePicker();
            return;
        }

        if (_entryButton == null)
            _entryButton = TryAddEntry();
    }

    private Button? TryAddEntry()
    {
        try
        {
            return TitleEntryButton.TryAdd(OpenPicker);
        }
        catch (Exception e)
        {
            _logger.Error("Could not add the merc-mode entry to the title screen", e);
            enabled = false;
            return null;
        }
    }

    private void OpenPicker()
    {
        _pickerOpen = true;
        _message = null;
        _pendingConfirm = null;
        _newName = "";
        RefreshSlots();
        _inputBlock.Suspend();
    }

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
    }

    private void OnGUI()
    {
        if (!_pickerOpen || !SessionFlow.OnTitleScreen)
            return;

        var (style, screenWidth) = MenuStyle.Begin();
        GUILayout.BeginArea(MenuStyle.Centered(screenWidth, 720, 640), style.Panel);
        DrawPicker(style);
        GUILayout.EndArea();
        RunPending();
    }

    private void DrawPicker(MenuStyle style)
    {
        GUILayout.Label("Mercenaries", style.Title);
        if (_message != null)
            GUILayout.Label(_message, style.Error);

        GUILayout.Space(8);
        GUILayout.Label("New outfit", style.Label);
        GUILayout.BeginHorizontal();
        _newName = GUILayout.TextField(_newName, OutfitName.MaxLength, style.Field, GUILayout.Height(40));
        if (MenuButton.Draw("Found outfit", style.Button, GUILayout.Width(180), GUILayout.Height(40)))
            Run(() => SessionFlow.NewOutfit(_newName));
        GUILayout.EndHorizontal();
        if (StartingScenarios.LoadProblem != null)
            GUILayout.Label(StartingScenarios.LoadProblem, style.Error);
        var scenario = StartingScenarios.All.FirstOrDefault();
        if (scenario != null)
            GUILayout.Label($"Starting scenario: {scenario.Name}\n{scenario.Blurb}", style.Note);

        GUILayout.Space(16);
        GUILayout.Label(_slots.Count == 0 ? "No outfits yet." : "Outfits", style.Label);
        _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
        foreach (var slot in _slots)
            DrawSlot(style, slot);
        GUILayout.EndScrollView();

        if (MenuButton.Draw("Back", style.Button, GUILayout.Height(40)))
            ClosePicker();
    }

    private void DrawSlot(MenuStyle style, Slot slot)
    {
        GUILayout.BeginHorizontal(GUI.skin.box);
        GUILayout.Label($"{slot.Metadata.Name}\n{slot.Status}\nLast played {slot.Metadata.LastPlayedUtc.ToLocalTime():yyyy-MM-dd HH:mm}", style.Label);
        if (_pendingConfirm is { } pending && pending.Slot == slot.Id)
        {
            var retire = pending.Action == SlotAction.Retire;
            if (MenuButton.Draw(retire ? "Confirm retire" : "Confirm delete", style.Button, GUILayout.Width(180), GUILayout.Height(48)))
                Run(() =>
                {
                    if (retire)
                        SessionFlow.Retire(slot.Id);
                    else
                        SessionFlow.Delete(slot.Id);
                    _pendingConfirm = null;
                    RefreshSlots();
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

    private enum SlotAction
    {
        Delete,
        Retire
    }
}
