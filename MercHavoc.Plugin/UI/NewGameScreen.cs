using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The title screen's New Game screen, a modal (<see cref="OptionsModal" />) of the options panel's parts: the starting
///     scenarios at the left, each with its funds and unit count; at the right the chosen one's Details (name, blurb and
///     start, <see cref="ScenarioStartView" />) or the outfit's Settings (<see cref="OutfitSettingRows" />, Reset All); below
///     them the outfit's name, Found Outfit and Back. The name field has the focus on opening; Enter in it founds, and
///     Escape leaves it for the scenario list. A refused founding shows its reason in a notice.
/// </summary>
[Feature(TitleMenu.FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._resolutionDropdown))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._volumeSliderMaster))]
[RequiresMember(typeof(ButtonDataSetter), nameof(ButtonDataSetter._toggleInteractable))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._confirmationPanel))]
internal sealed class NewGameScreen : OptionsModal
{
    private const int Padding = 16;
    private const float Spacing = 8f;
    private const float ListWidth = 400f;
    private const float ActionWidth = 160f;
    private const float PrimaryWidth = 200f;
    private const float ActionHeight = 40f;
    private const float TitleSize = 24f;
    private const float NoteSize = 15f;
    private static readonly Vector2 WindowMin = new(0.1f, 0.08f);
    private static readonly Vector2 WindowMax = new(0.9f, 0.92f);

    private readonly List<(string Id, Button Entry)> _entries = [];
    private ILogger _logger = null!;
    private IReadOnlyList<StartingScenario> _scenarios = [];
    private string? _chosen;
    private Tab _tab;
    private OutfitSettings _settings = null!;
    private RectTransform _list = null!;
    private RectTransform _page = null!;
    private TMP_InputField _name = null!;
    private Button _found = null!;
    private OutfitSettingRows? _rows;
    private Button? _reset;
    private bool _due;

    /// <summary>Opens the screen over the title screen's root canvas <paramref name="canvas" />, unless it is open.</summary>
    public static void Open(Canvas canvas, ILogger logger)
    {
        if (Showing<NewGameScreen>())
            return;
        Show<NewGameScreen>(canvas, "MercHavoc.NewGame", ScreenDim, screen => screen._logger = logger);
    }

    protected override GameObject? FirstSelected => _name == null ? null : _name.gameObject;

    protected override void Build()
    {
        _scenarios = StartingScenarios.Offered;
        _chosen = _scenarios.FirstOrDefault()?.Id;
        _settings = OutfitSettingsContent.Catalog.Defaults();

        var window = (RectTransform)new GameObject("MercHavoc.NewGameWindow", typeof(RectTransform)).transform;
        window.SetParent(transform, false);
        OptionsParts.Span(window, WindowMin, WindowMax);
        var column = OptionsParts.Column(Parts.Window(window), Spacing);
        column.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding + 4, Padding);

        Parts.Text(column, "New Game", TitleSize);
        var panes = OptionsParts.Row(column, Padding);
        OptionsParts.Layout(panes).flexibleHeight = 1f;
        var left = OptionsParts.Column(panes, Spacing);
        var list = OptionsParts.Layout(left);
        list.minWidth = list.preferredWidth = ListWidth;
        list.flexibleWidth = 0f;
        list.flexibleHeight = 1f;
        Parts.Section(left, "Scenario");
        if (StartingScenarios.LoadProblem is { } problem)
            Parts.Text(left, problem, NoteSize, OptionsParts.ProblemColor);
        _list = Parts.ScrollList(left, 4f);

        var right = OptionsParts.Column(panes, Spacing);
        OptionsParts.Widen(right);
        OptionsParts.Layout(right).flexibleHeight = 1f;
        Parts.Tabs(right, ["Details", "Settings"], (int)_tab, index =>
        {
            _tab = (Tab)index;
            _due = true;
        });
        _page = Parts.ScrollList(right, Spacing);

        var actions = OptionsParts.Row(column, Spacing);
        var nameSlot = OptionsParts.Slot(actions, ListWidth);
        OptionsParts.Size(nameSlot, ListWidth, ActionHeight);
        _name = Parts.Field(nameSlot, "", "Outfit name", _ => { });
        _name.characterLimit = OutfitName.MaxLength;
        _name.onValueChanged.AddListener(_ => RefreshFound());
        _name.onSubmit.AddListener(_ => Found());
        OptionsParts.Slot(actions, 0f);
        _found = OptionsParts.Primary(Action(actions, "Found Outfit", PrimaryWidth, Found));
        OptionsParts.Widen(OptionsParts.Slot(actions, 0f));
        Action(actions, "Back", ActionWidth, Close);

        BuildList();
        BuildPage();
        RefreshFound();
        OptionsParts.Navigable(window);
    }

    protected override void Tick(bool escaped)
    {
        // An Escape that left the name field moves the keys' selection on to the chosen scenario.
        var events = EventSystem.current;
        if (escaped && events != null && events.currentSelectedGameObject == null)
            events.SetSelectedGameObject(ChosenEntry());
        if (!_due)
            return;
        _due = false;
        var selected = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
        var listed = selected != null && selected.transform.IsChildOf(_list);
        BuildList();
        BuildPage();
        RefreshFound();
        OptionsParts.Navigable(_list);
        OptionsParts.Navigable(_page);
        if (listed && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(ChosenEntry());
    }

    private Button Action(Transform row, string label, float width, Action onClick)
    {
        var slot = OptionsParts.Slot(row, width);
        OptionsParts.Size(slot, width, ActionHeight);
        return Parts.Button(slot, label, onClick);
    }

    private StartingScenario? Chosen => _scenarios.FirstOrDefault(scenario => scenario.Id == _chosen);

    private GameObject? ChosenEntry()
    {
        var entry = _entries.FirstOrDefault(entry => entry.Id == _chosen).Entry;
        return entry == null ? null : entry.gameObject;
    }

    private void RefreshFound() => _found.interactable = Chosen != null && _name.text.Trim().Length > 0;

    private void BuildList()
    {
        Clear(_list);
        _entries.Clear();
        foreach (var scenario in _scenarios)
        {
            var entry = Parts.Entry(_list, scenario.Name, Summary(scenario), () =>
            {
                _chosen = scenario.Id;
                _due = true;
            }, scenario.Id == _chosen);
            _entries.Add((scenario.Id, entry));
        }
    }

    private static string Summary(StartingScenario scenario)
    {
        var units = scenario.Units.Sum(entry => entry.Count);
        return $"{MercText.Scrip(scenario.StartingFunds)} | {units} {(units == 1 ? "unit" : "units")}";
    }

    private void BuildPage()
    {
        Clear(_page);
        _rows = null;
        _reset = null;
        if (_tab == Tab.Settings)
        {
            BuildSettings();
            return;
        }

        if (Chosen is not { } chosen)
        {
            Parts.Text(_page, "No starting scenarios", color: OptionsParts.MutedColor);
            return;
        }

        Parts.Text(_page, chosen.Name, TitleSize);
        Parts.Text(_page, chosen.Blurb, color: OptionsParts.MutedColor);
        try
        {
            ScenarioStartView.Build(Parts, _page, chosen.StartingFunds, StartingScenarios.Preview(chosen));
        }
        catch (Exception e)
        {
            _logger.Error($"Could not show the start of scenario '{chosen.Id}'", e);
        }
    }

    private void BuildSettings()
    {
        _rows = new OutfitSettingRows(Parts, _page, OutfitSettingsContent.Catalog, _settings, RefreshReset);
        var row = OptionsParts.Row(_page, Spacing);
        OptionsParts.Widen(OptionsParts.Slot(row, 0f));
        _reset = Action(row, "Reset All", ActionWidth, () => _rows?.Reset());
        RefreshReset();
    }

    private void RefreshReset()
    {
        if (_reset != null && _rows != null)
            _reset.interactable = !_rows.AtDefaults;
    }

    private void Found()
    {
        if (!_found.interactable)
            return;
        var name = _name.text;
        var problem = MenuAction.Run(() => TitleMenu.FoundOutfit(name, _chosen, _settings), _logger);
        if (!SessionFlow.OnTitleScreen || this == null)
            return;
        if (problem == null)
        {
            Close();
            return;
        }

        try
        {
            ConfirmDialog.Notice(RootCanvas, problem);
        }
        catch (Exception e)
        {
            _logger.Error("Could not show why founding failed", e);
        }
    }

    private static void Clear(Transform parent)
    {
        for (var i = parent.childCount - 1; i >= 0; i--)
            DestroyImmediate(parent.GetChild(i).gameObject);
    }

    private enum Tab
    {
        Details,
        Settings
    }
}
