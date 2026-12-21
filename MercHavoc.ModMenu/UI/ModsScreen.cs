using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Plugins;
using MercHavoc.Common.Requirements;
using MercHavoc.ModMenu.Model;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.ModMenu.UI;

/// <summary>
///     The mods screen, a modal window (<see cref="OptionsModal" />) over the title screen or the escape menu: the installed
///     mods at the left, the chosen one's switch and settings at the right. Escape and the gamepad's Back leave a key capture
///     first.
/// </summary>
[Feature(ModsButtons.FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._resolutionDropdown))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._volumeSliderMaster))]
[RequiresMember(typeof(ButtonDataSetter), nameof(ButtonDataSetter._toggleInteractable))]
internal sealed class ModsScreen : OptionsModal
{
    private const int Padding = 16;
    private const int SearchableCount = 10;
    private const float Spacing = 8f;
    private const float ListWidth = 400f;
    private const float ActionWidth = 160f;
    private const float ActionHeight = 40f;
    private const float TitleSize = 24f;
    private const float NoteSize = 15f;
    private static readonly Vector2 WindowMin = new(0.1f, 0.08f);
    private static readonly Vector2 WindowMax = new(0.9f, 0.92f);

    private static string? _chosen;
    private static bool _advanced;

    private readonly List<SettingRow> _rows = [];
    private ILogger _logger = null!;
    private RectTransform _list = null!;
    private RectTransform _page = null!;
    private TMP_Text _status = null!;
    private Button _resetAll = null!;
    private IReadOnlyList<Mod> _mods = [];
    private ModSettings _settings = null!;
    private KeyCapture? _capture;
    private SettingRow? _capturing;
    private string _search = "";
    private bool _inGame;
    private bool _confirmReset;
    private bool _listDue;
    private bool _pageDue;
    private int _captureFrame;

    /// <summary>Opens the screen over the root canvas <paramref name="canvas" />, unless it is open.</summary>
    public static void Open(Canvas canvas, bool inGame, ILogger logger)
    {
        if (Showing<ModsScreen>())
            return;
        Show<ModsScreen>(canvas, "MercHavoc.Mods", ScreenDim, screen =>
        {
            screen._logger = logger;
            screen._inGame = inGame;
            screen._mods = Mod.List(InstalledPlugins.All());
        });
    }

    protected override void Build()
    {
        var window = (RectTransform)new GameObject("MercHavoc.ModsWindow", typeof(RectTransform)).transform;
        window.SetParent(transform, false);
        OptionsParts.Span(window, WindowMin, WindowMax);
        var column = OptionsParts.Column(Parts.Window(window), Spacing);
        column.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding + 4, Padding);

        Parts.Text(column, "Mods", TitleSize);
        var panes = OptionsParts.Row(column, Padding);
        OptionsParts.Layout(panes).flexibleHeight = 1f;
        var left = OptionsParts.Column(panes, Spacing);
        var list = OptionsParts.Layout(left);
        list.minWidth = list.preferredWidth = ListWidth;
        list.flexibleWidth = 0f;
        list.flexibleHeight = 1f;
        if (_mods.Count > SearchableCount)
            Parts.Field(OptionsParts.Slot(left, 0f), "", "Search", _ => { }).onValueChanged.AddListener(text =>
            {
                _search = text;
                BuildList();
            });
        _list = Parts.ScrollList(left, 4f);
        _page = OptionsParts.Column(panes, Spacing);
        OptionsParts.Widen(_page);
        OptionsParts.Layout(_page).flexibleHeight = 1f;

        var actions = OptionsParts.Row(column, Spacing);
        var check = OptionsParts.Slot(actions, 24f);
        OptionsParts.Size(check, 24f, ActionHeight);
        Parts.Check(check, _advanced, on =>
        {
            _advanced = on;
            _pageDue = true;
        });
        var advanced = Parts.Text(actions, "Advanced");
        OptionsParts.Size(advanced, 120f, ActionHeight);
        advanced.alignment = TextAlignmentOptions.Left;
        _status = Parts.Text(actions, "", NoteSize, OptionsParts.ProblemColor);
        _status.alignment = TextAlignmentOptions.Left;
        OptionsParts.Widen(_status);
        _resetAll = Action(actions, "Reset All", ResetAll);
        Action(actions, "Close", Close);

        if (_mods.All(mod => Key(mod) != _chosen))
            _chosen = _mods.Select(Key).FirstOrDefault();
        BuildList();
        BuildPage();
    }

    private Button Action(Transform row, string label, Action onClick)
    {
        var slot = OptionsParts.Slot(row, ActionWidth);
        OptionsParts.Size(slot, ActionWidth, ActionHeight);
        return Parts.Button(slot, label, onClick);
    }

    private void BuildList()
    {
        Clear(_list);
        foreach (var mod in _mods.Where(mod => mod.Matches(_search)))
        {
            var entry = Parts.Entry(_list, mod.Failed ? $"{mod.Name} (failed)" : mod.Name, () =>
            {
                _chosen = Key(mod);
                _listDue = true;
                _pageDue = true;
            }, Key(mod) == _chosen);
            if (mod.Failed)
                entry.GetComponentInChildren<TMP_Text>(true).color = OptionsParts.EntryProblemColor;
        }
    }

    private void BuildPage()
    {
        EndCapture(null);
        Clear(_page);
        _rows.Clear();
        _confirmReset = false;
        _status.text = "";
        Label(_resetAll, "Reset All");
        _resetAll.gameObject.SetActive(false);
        if (_mods.FirstOrDefault(mod => Key(mod) == _chosen) is not { } chosen)
            return;

        Parts.Text(_page, chosen.Name, TitleSize);
        Parts.Text(_page, string.Join("  ", new[] { chosen.Version, PlainText.Line(chosen.Guid, 80) }.Where(text => text.Length > 0)), NoteSize, OptionsParts.MutedColor);
        if (chosen.Problem.Length > 0)
            Parts.Text(_page, chosen.Problem, NoteSize, OptionsParts.ProblemColor);
        if (ModMenuPlugin.Switches?.Find(chosen.Guid) is { } @switch)
            BuildSwitch(@switch);

        _settings = ModSettings.Of(chosen.Guid == null ? null : ConfigOf(chosen.Guid), _logger);
        var sections = _settings.Sections(_advanced);
        if (sections.Count == 0)
        {
            if (!chosen.Failed)
                Parts.Text(_page, _settings.Sections(true).Count == 0 ? "No settings" : "Advanced settings only", color: OptionsParts.MutedColor);
            return;
        }

        _resetAll.gameObject.SetActive(true);
        var content = Parts.ScrollList(_page, 14f);
        foreach (var (name, settings) in sections)
        {
            Parts.Section(content, name);
            foreach (var setting in settings)
                BuildRow(content, setting);
        }
    }

    // What a mod adds to its settings can throw; the row is left out then.
    private void BuildRow(Transform content, Setting setting)
    {
        var count = content.childCount;
        try
        {
            _rows.Add(new SettingRow(Parts, content, setting, _inGame, RefreshRows, BeginCapture));
        }
        catch (Exception e)
        {
            _logger.Error($"Could not show the setting [{setting.Section}] {setting.Name}", e);
            while (content.childCount > count)
                DestroyImmediate(content.GetChild(content.childCount - 1).gameObject);
        }
    }

    private void BuildSwitch(ModSwitch @switch)
    {
        var row = OptionsParts.Row(_page, 12f);
        TMP_Text state = null!;
        Toggle check = null!;
        check = Parts.Check(OptionsParts.Slot(row, 24f), @switch.IsOn, on =>
        {
            _status.text = @switch.Set(on) ?? "";
            Show();
        });
        check.interactable = @switch.CanChange(_inGame);
        state = Parts.Text(row, "");
        OptionsParts.Size(state, 400f, OptionsParts.LineHeight);
        state.alignment = TextAlignmentOptions.Left;
        Show();
        return;

        void Show()
        {
            check.SetIsOnWithoutNotify(@switch.IsOn);
            state.text = (@switch.IsOn ? "On" : "Off") + (@switch.NeedsRestart ? " - restart to apply" : @switch.CanChange(_inGame) ? "" : " - title screen only");
        }
    }

    // The config file belongs to the managed object, so it can be read after the game destroyed the component.
    private static ConfigFile? ConfigOf(string guid) =>
        Chainloader.PluginInfos.TryGetValue(guid, out var plugin) && plugin.Instance is { } instance ? instance.Config : null;

    private void RefreshRows()
    {
        foreach (var row in _rows)
            row.Refresh();
    }

    private void ResetAll()
    {
        if (!_confirmReset)
        {
            _confirmReset = true;
            Label(_resetAll, "Confirm");
            return;
        }

        _confirmReset = false;
        Label(_resetAll, "Reset All");
        _status.text = _settings.Reset(_advanced, _inGame) ?? "";
        RefreshRows();
    }

    protected override bool Busy => _capture != null;

    protected override bool TakeEscape()
    {
        if (_capture == null)
            return false;
        EndCapture(null);
        return true;
    }

    protected override void Tick(bool escaped)
    {
        if (!escaped && _capture != null)
            Capture();
        if (_listDue)
        {
            _listDue = false;
            BuildList();
        }

        if (_pageDue)
        {
            _pageDue = false;
            BuildPage();
        }
    }

    private void BeginCapture(SettingRow row)
    {
        EndCapture(null);
        _capture = new KeyCapture(row.TakesShortcut);
        _capturing = row;
        // Left selected, the button would take Space and Enter as presses.
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
        _captureFrame = Time.frameCount;
    }

    private void Capture()
    {
        if (Time.frameCount <= _captureFrame)
            return;
        // A click leaves the capture; one on a key's button starts another as it is let go.
        if (UnityInput.Current.GetKeyDown(KeyCode.Mouse0))
        {
            EndCapture(null);
            return;
        }

        var keys = UnityInput.Current.SupportedKeyCodes.Where(key => key != KeyCode.None && key != KeyCode.Mouse0).Distinct().ToList();
        var key = _capture!.Next(Names(keys, UnityInput.Current.GetKeyDown), Names(keys, UnityInput.Current.GetKey), Names(keys, UnityInput.Current.GetKeyUp));
        if (key != null)
            EndCapture(key);
    }

    private static IReadOnlyList<string> Names(IEnumerable<KeyCode> keys, Func<KeyCode, bool> state) => keys.Where(state).Select(key => key.ToString()).ToList();

    private void EndCapture(string? key)
    {
        var row = _capturing;
        _capture = null;
        _capturing = null;
        row?.Captured(key);
    }

    // A mod that was left out has no GUID.
    private static string Key(Mod mod) => mod.Guid ?? $"{mod.Name} {mod.Version}";

    private static void Label(Button button, string label) => button.GetComponentInChildren<TMP_Text>(true).text = label;

    private static void Clear(Transform parent)
    {
        for (var i = parent.childCount - 1; i >= 0; i--)
            DestroyImmediate(parent.GetChild(i).gameObject);
    }
}
