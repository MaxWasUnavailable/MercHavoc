using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Saves;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The merc-mode menus: the title screen entry with its slot picker (new, continue, retire, delete), and the main game
///     menu's button back to the title screen. IMGUI drawn on a hidden persistent GameObject.
/// </summary>
internal sealed class MercModeMenu : MonoBehaviour
{
    private const float ReferenceHeight = 1080f;
    private const int FontSize = 20;
    private static readonly Rect HubButtonArea = new(1140, 22, 250, 56);

    private ILogger _logger = null!;
    private Button? _entryButton;
    private bool _pickerOpen;
    private IReadOnlyList<Slot> _slots = [];
    private string _newName = "";
    private (SlotId Slot, SlotAction Action)? _pendingConfirm;
    private string? _message;
    private Vector2 _scroll;
    private EventSystem? _suspendedEventSystem;
    private GUIStyle? _label, _button, _field, _title, _error, _note, _panel;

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
        if (_suspendedEventSystem != null)
            _suspendedEventSystem.enabled = true;
        _suspendedEventSystem = null;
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

        // The vanilla buttons sit behind the picker; suspend UGUI input so clicks don't reach them.
        var eventSystem = EventSystem.current;
        if (eventSystem != null && eventSystem.enabled)
        {
            eventSystem.enabled = false;
            _suspendedEventSystem = eventSystem;
        }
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
        var scale = Screen.height / ReferenceHeight;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        EnsureStyles();

        if (_pickerOpen && SessionFlow.OnTitleScreen)
        {
            var width = 720f;
            var height = 640f;
            var screenWidth = Screen.width / scale;
            GUILayout.BeginArea(new Rect((screenWidth - width) / 2, (ReferenceHeight - height) / 2, width, height), _panel);
            DrawPicker();
            GUILayout.EndArea();
        }
        else if (SessionFlow.InHub)
        {
            DrawHubButton();
        }
    }

    private void DrawPicker()
    {
        GUILayout.Label("Mercenaries", _title);
        if (_message != null)
            GUILayout.Label(_message, _error);

        GUILayout.Space(8);
        GUILayout.Label("New outfit", _label);
        GUILayout.BeginHorizontal();
        _newName = GUILayout.TextField(_newName, OutfitName.MaxLength, _field, GUILayout.Height(40));
        if (GUILayout.Button("Found outfit", _button, GUILayout.Width(180), GUILayout.Height(40)))
            Run(() => SessionFlow.NewOutfit(_newName));
        GUILayout.EndHorizontal();
        if (StartingScenarios.LoadProblem != null)
            GUILayout.Label(StartingScenarios.LoadProblem, _error);
        var scenario = StartingScenarios.All.FirstOrDefault();
        if (scenario != null)
            GUILayout.Label($"Starting scenario: {scenario.Name}\n{scenario.Blurb}", _note);

        GUILayout.Space(16);
        GUILayout.Label(_slots.Count == 0 ? "No outfits yet." : "Outfits", _label);
        _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
        foreach (var slot in _slots)
            DrawSlot(slot);
        GUILayout.EndScrollView();

        if (GUILayout.Button("Back", _button, GUILayout.Height(40)))
            ClosePicker();
    }

    private void DrawSlot(Slot slot)
    {
        GUILayout.BeginHorizontal(GUI.skin.box);
        GUILayout.Label($"{slot.Metadata.Name}\n{slot.Status}\nLast played {slot.Metadata.LastPlayedUtc.ToLocalTime():yyyy-MM-dd HH:mm}", _label);
        if (_pendingConfirm is { } pending && pending.Slot == slot.Id)
        {
            var retire = pending.Action == SlotAction.Retire;
            if (GUILayout.Button(retire ? "Confirm retire" : "Confirm delete", _button, GUILayout.Width(180), GUILayout.Height(48)))
                Run(() =>
                {
                    if (retire)
                        SessionFlow.Retire(slot.Id);
                    else
                        SessionFlow.Delete(slot.Id);
                    _pendingConfirm = null;
                    RefreshSlots();
                });
            if (GUILayout.Button("Keep", _button, GUILayout.Width(100), GUILayout.Height(48)))
                _pendingConfirm = null;
        }
        else
        {
            if (slot.CanContinue)
            {
                if (GUILayout.Button("Continue", _button, GUILayout.Width(140), GUILayout.Height(48)))
                    Run(() => SessionFlow.Continue(slot.Id));
                if (GUILayout.Button("Retire", _button, GUILayout.Width(100), GUILayout.Height(48)))
                    _pendingConfirm = (slot.Id, SlotAction.Retire);
            }

            if (GUILayout.Button("Delete", _button, GUILayout.Width(100), GUILayout.Height(48)))
                _pendingConfirm = (slot.Id, SlotAction.Delete);
        }

        GUILayout.EndHorizontal();
    }

    private void DrawHubButton()
    {
        GUILayout.BeginArea(HubButtonArea);
        GUILayout.BeginHorizontal();
        if (ActiveOutfit.Name != null)
            GUILayout.Label(ActiveOutfit.Name, _label, GUILayout.MaxWidth(120));
        if (GUILayout.Button("Title screen", _button, GUILayout.ExpandHeight(true)))
            Run(SessionFlow.ReturnToTitle);
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
        if (_message != null)
            GUI.Label(new Rect(HubButtonArea.x, HubButtonArea.yMax + 4, 600, 60), _message, _error);
    }

    private void Run(Action action)
    {
        try
        {
            _message = null;
            action();
        }
        catch (InvalidOperationException e)
        {
            _message = e.Message;
            _logger.Warn(e.Message);
        }
        catch (Exception e)
        {
            _message = $"Something went wrong: {e.Message}";
            _logger.Error("Merc-mode menu action failed", e);
        }
    }

    private enum SlotAction
    {
        Delete,
        Retire
    }

    private void EnsureStyles()
    {
        if (_label != null)
            return;

        _label = new GUIStyle(GUI.skin.label) { fontSize = FontSize, wordWrap = true };
        _button = new GUIStyle(GUI.skin.button) { fontSize = FontSize };
        _field = new GUIStyle(GUI.skin.textField) { fontSize = FontSize };
        _title = new GUIStyle(GUI.skin.label) { fontSize = FontSize + 8 };
        _error = new GUIStyle(_label) { normal = { textColor = new Color(1f, 0.45f, 0.4f) } };
        _note = new GUIStyle(_label) { fontSize = FontSize - 2, normal = { textColor = new Color(0.75f, 0.75f, 0.75f) } };

        var background = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        background.SetPixel(0, 0, new Color(0.12f, 0.12f, 0.12f, 1f));
        background.Apply();
        _panel = new GUIStyle { normal = { background = background }, padding = new RectOffset(16, 16, 12, 16) };
    }
}
