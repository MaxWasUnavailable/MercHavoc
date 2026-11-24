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
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.ModMenu.UI;

/// <summary>
///     The mods screen, a modal window over the title screen or the escape menu: the installed mods at the left, the chosen
///     one's switch and settings at the right. The canvas's other controls take no input meanwhile, the game stays paused
///     as the escape menu left it, and the mission's HUD is covered (<see cref="HudCover" />). Escape and the gamepad's Back
///     leave a key capture, else a text field or an open list, else the screen; the screen is in the block list of every
///     <see cref="PanelNavigation" />, for some frames longer than it shows, so no press reaches the escape menu too.
/// </summary>
[Feature(ModsButtons.FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
internal sealed class ModsScreen : MonoBehaviour
{
    private const int SortingOrder = 100;
    private const int Padding = 16;
    private const int HeldFrames = 3;
    private const int SearchableCount = 10;
    private const float Spacing = 8f;
    private const float ListWidth = 400f;
    private const float ActionWidth = 160f;
    private const float ActionHeight = 40f;
    private const float TitleSize = 24f;
    private const float NoteSize = 15f;
    private static readonly Vector2 WindowMin = new(0.1f, 0.08f);
    private static readonly Vector2 WindowMax = new(0.9f, 0.92f);
    private static readonly Color DimColor = new(0f, 0f, 0f, 0.75f);
    private static readonly Color FailedEntryColor = new(0.6f, 0.05f, 0.05f);

    private static ModsScreen? _open;
    private static string? _chosen;
    private static bool _advanced;

    private readonly List<PanelNavigation> _navigation = [];
    private readonly List<SettingRow> _rows = [];
    private ILogger _logger = null!;
    private MenuParts _parts = null!;
    private RectTransform _window = null!;
    private RectTransform _list = null!;
    private RectTransform _page = null!;
    private TMP_Text _status = null!;
    private Button _resetAll = null!;
    private CanvasGroup? _cover;
    private bool _ownCover;
    private List<HudHider> _hudHiders = [];
    private IReadOnlyList<Mod> _mods = [];
    private ModSettings _settings = null!;
    private KeyCapture? _capture;
    private SettingRow? _capturing;
    private string _search = "";
    private bool _inGame;
    private bool _confirmReset;
    private bool _listDue;
    private bool _pageDue;
    private bool _closeDue;
    private bool _released;
    private int _busyFrame = -HeldFrames;
    private int _closedFrame = -1;
    private int _captureFrame;

    /// <summary>Opens the screen over the root canvas <paramref name="canvas" />, unless it is open.</summary>
    public static void Open(Canvas canvas, bool inGame, ILogger logger)
    {
        if (_open != null)
            return;
        var parts = new MenuParts(canvas);
        var host = new GameObject("MercHavoc.Mods", typeof(RectTransform));
        host.SetActive(false);
        var screen = host.AddComponent<ModsScreen>();
        screen._parts = parts;
        try
        {
            var dim = (RectTransform)host.transform;
            dim.SetParent(canvas.transform, false);
            Span(dim, Vector2.zero, Vector2.one);
            var image = host.AddComponent<Image>();
            image.color = DimColor;
            host.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var layer = host.AddComponent<Canvas>();
            host.AddComponent<GraphicRaycaster>();
            screen._logger = logger;
            screen._inGame = inGame;
            screen._mods = Mod.List(InstalledPlugins.All());
            host.SetActive(true);
            // Set on an active canvas; drawn and hit-tested above the menu's panels, some of which sort above their canvas.
            layer.overrideSorting = true;
            layer.sortingLayerID = canvas.sortingLayerID;
            layer.sortingOrder = canvas.sortingOrder + SortingOrder;
            screen.Build();
            screen.TakeOver(canvas);
            _open = screen;
        }
        catch
        {
            screen.Release();
            Destroy(host);
            throw;
        }
    }

    private void Build()
    {
        _window = (RectTransform)new GameObject("MercHavoc.ModsWindow", typeof(RectTransform)).transform;
        _window.SetParent(transform, false);
        Span(_window, WindowMin, WindowMax);
        var column = MenuParts.Column(_parts.Window(_window), Spacing);
        column.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding + 4, Padding);

        _parts.Text(column, "Mods", TitleSize);
        var panes = MenuParts.Row(column, Padding);
        MenuParts.Layout(panes).flexibleHeight = 1f;
        var left = MenuParts.Column(panes, Spacing);
        var list = MenuParts.Layout(left);
        list.minWidth = list.preferredWidth = ListWidth;
        list.flexibleWidth = 0f;
        list.flexibleHeight = 1f;
        if (_mods.Count > SearchableCount)
            _parts.Field(MenuParts.Slot(left, 0f), "", "Search", _ => { }).onValueChanged.AddListener(text =>
            {
                _search = text;
                BuildList();
            });
        _list = _parts.ScrollList(left, 4f);
        _page = MenuParts.Column(panes, Spacing);
        MenuParts.Widen(_page);
        MenuParts.Layout(_page).flexibleHeight = 1f;

        var actions = MenuParts.Row(column, Spacing);
        var check = MenuParts.Slot(actions, 24f);
        MenuParts.Size(check, 24f, ActionHeight);
        _parts.Check(check, _advanced, on =>
        {
            _advanced = on;
            _pageDue = true;
        });
        var advanced = _parts.Text(actions, "Advanced");
        MenuParts.Size(advanced, 120f, ActionHeight);
        advanced.alignment = TextAlignmentOptions.Left;
        _status = _parts.Text(actions, "", NoteSize, MenuParts.ProblemColor);
        _status.alignment = TextAlignmentOptions.Left;
        MenuParts.Widen(_status);
        _resetAll = Action(actions, "Reset All", ResetAll);
        Action(actions, "Close", () => _closeDue = true);

        if (_mods.All(mod => Key(mod) != _chosen))
            _chosen = _mods.Select(Key).FirstOrDefault();
        BuildList();
        BuildPage();
    }

    private Button Action(Transform row, string label, Action onClick)
    {
        var slot = MenuParts.Slot(row, ActionWidth);
        MenuParts.Size(slot, ActionWidth, ActionHeight);
        return _parts.Button(slot, label, onClick);
    }

    private void BuildList()
    {
        Clear(_list);
        foreach (var mod in _mods.Where(mod => mod.Matches(_search)))
        {
            var entry = _parts.Entry(_list, mod.Failed ? $"{mod.Name} (failed)" : mod.Name, () =>
            {
                _chosen = Key(mod);
                _listDue = true;
                _pageDue = true;
            }, Key(mod) == _chosen);
            if (mod.Failed)
                entry.GetComponentInChildren<TMP_Text>(true).color = FailedEntryColor;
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

        _parts.Text(_page, chosen.Name, TitleSize);
        _parts.Text(_page, string.Join("  ", new[] { chosen.Version, PlainText.Line(chosen.Guid, 80) }.Where(text => text.Length > 0)), NoteSize, MenuParts.MutedColor);
        if (chosen.Problem.Length > 0)
            _parts.Text(_page, chosen.Problem, NoteSize, MenuParts.ProblemColor);
        if (ModMenuPlugin.Switches?.Find(chosen.Guid) is { } @switch)
            BuildSwitch(@switch);

        _settings = ModSettings.Of(chosen.Guid == null ? null : ConfigOf(chosen.Guid), _logger);
        var sections = _settings.Sections(_advanced);
        if (sections.Count == 0)
        {
            if (!chosen.Failed)
                _parts.Text(_page, _settings.Sections(true).Count == 0 ? "No settings" : "Advanced settings only", color: MenuParts.MutedColor);
            return;
        }

        _resetAll.gameObject.SetActive(true);
        var content = _parts.ScrollList(_page, 14f);
        foreach (var (name, settings) in sections)
        {
            _parts.Section(content, name);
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
            _rows.Add(new SettingRow(_parts, content, setting, _inGame, RefreshRows, BeginCapture));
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
        var row = MenuParts.Row(_page, 12f);
        TMP_Text state = null!;
        Toggle check = null!;
        check = _parts.Check(MenuParts.Slot(row, 24f), @switch.IsOn, on =>
        {
            _status.text = @switch.Set(on) ?? "";
            Show();
        });
        check.interactable = @switch.CanChange(_inGame);
        state = _parts.Text(row, "");
        MenuParts.Size(state, 400f, MenuParts.LineHeight);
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

    private void Update()
    {
        if (_closedFrame >= 0)
        {
            if (Time.frameCount > _closedFrame + HeldFrames)
                Destroy(gameObject);
            return;
        }

        if (EscapePressed())
            Escape();
        else if (_capture != null)
            Capture();
        if (_closeDue)
        {
            Close();
            return;
        }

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

    private void LateUpdate()
    {
        if (_closedFrame < 0 && (_capture != null || FocusedField() != null || OpenList() != null))
            _busyFrame = Time.frameCount;
    }

    private static bool EscapePressed() =>
        Keyboard.current?.escapeKey.wasPressedThisFrame == true || Gamepad.current?.buttonEast.wasPressedThisFrame == true;

    private void Escape()
    {
        if (_capture != null)
            EndCapture(null);
        else if (FocusedField() is { } field && field != null)
            MenuParts.Cancel(field);
        else if (OpenList() is { } list && list != null)
            list.Hide();
        else if (Time.frameCount > _busyFrame + HeldFrames)
            _closeDue = true;
        // A field or a list took the press itself; a field left selected would take the focus back on the next one.
        else if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private TMP_InputField? FocusedField() => GetComponentsInChildren<TMP_InputField>().FirstOrDefault(field => field.isFocused);

    private TMP_Dropdown? OpenList() => GetComponentsInChildren<TMP_Dropdown>().FirstOrDefault(dropdown => dropdown.IsExpanded);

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

    // Takes the input of the menu under the screen and covers the mission's HUD, whose Home key would hide the canvas.
    private void TakeOver(Canvas canvas)
    {
        foreach (var navigation in FindObjectsByType<PanelNavigation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            navigation._blockList.Add(gameObject);
            _navigation.Add(navigation);
        }

        _cover = canvas.GetComponent<CanvasGroup>();
        _ownCover = _cover == null;
        if (_ownCover)
            _cover = canvas.gameObject.AddComponent<CanvasGroup>();
        _cover!.interactable = false;
        _hudHiders = FindObjectsByType<HudHider>(FindObjectsSortMode.None).Where(hider => hider.enabled).ToList();
        foreach (var hider in _hudHiders)
            hider.enabled = false;
        HudCover.Active = true;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    // Shows the menu again; the object stays in the block lists for some frames.
    private void Close()
    {
        Release();
        _closedFrame = Time.frameCount;
        GetComponent<Canvas>().enabled = false;
        GetComponent<GraphicRaycaster>().enabled = false;
        Destroy(_window.gameObject);
    }

    private void Release()
    {
        if (_released)
            return;
        _released = true;
        if (_open == this)
            _open = null;
        HudCover.Active = false;
        foreach (var hider in _hudHiders.Where(hider => hider != null))
            hider.enabled = true;
        _hudHiders = [];
        if (_cover != null)
        {
            _cover.interactable = true;
            if (_ownCover)
                Destroy(_cover);
        }

        _cover = null;
        _parts.Dispose();
    }

    private void OnDestroy()
    {
        Release();
        foreach (var navigation in _navigation.Where(navigation => navigation != null))
            navigation._blockList.Remove(gameObject);
    }

    // A mod that was left out has no GUID.
    private static string Key(Mod mod) => mod.Guid ?? $"{mod.Name} {mod.Version}";

    private static void Label(Button button, string label) => button.GetComponentInChildren<TMP_Text>(true).text = label;

    private static void Clear(Transform parent)
    {
        for (var i = parent.childCount - 1; i >= 0; i--)
            DestroyImmediate(parent.GetChild(i).gameObject);
    }

    private static void Span(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
