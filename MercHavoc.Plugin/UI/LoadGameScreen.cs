using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The title screen's Load Game screen, a modal (<see cref="OptionsModal" />) of the options panel's parts: the outfits
///     by last played at the left, each with its status line, the one Continue would load chosen on opening; the chosen
///     outfit's details at the right; Continue, Retire and Delete below them, retire and delete confirmed in the title's
///     confirmation panel (<see cref="ConfirmDialog" />), and Back. An outfit that has ended or can't be read has only
///     Delete. A refused action shows its reason in a notice. The list scrolls to show the chosen outfit and the selected
///     entry. Choosing another changes only the two entries and the details; after an action the screen lists the outfits
///     anew, and after a delete the outfit that took the deleted one's place is chosen. Once Continue loads an outfit the
///     screen takes no more input.
/// </summary>
[Feature(TitleMenu.FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._resolutionDropdown))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._volumeSliderMaster))]
[RequiresMember(typeof(ButtonDataSetter), nameof(ButtonDataSetter._toggleInteractable))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._confirmationPanel))]
internal sealed class LoadGameScreen : OptionsModal
{
    private const int Padding = 16;
    private const float Spacing = 8f;
    private const float ListWidth = 400f;
    private const float LabelWidth = 240f;
    private const float ActionWidth = 160f;
    private const float PrimaryWidth = 200f;
    private const float ActionHeight = 40f;
    private const float TitleSize = 24f;
    private static readonly Vector2 WindowMin = new(0.1f, 0.08f);
    private static readonly Vector2 WindowMax = new(0.9f, 0.92f);

    private readonly List<(SlotId Id, Button Entry)> _entries = [];
    private ILogger _logger = null!;
    private IReadOnlyList<Slot> _slots = [];
    private SlotId? _chosen;
    private RectTransform _list = null!;
    private RectTransform _page = null!;
    private Button _continue = null!;
    private Button _retire = null!;
    private Button _delete = null!;
    private bool _due;
    private GameObject? _revealed;

    /// <summary>Opens the screen over the title screen's root canvas <paramref name="canvas" />, unless it is open.</summary>
    public static void Open(Canvas canvas, ILogger logger)
    {
        if (Showing<LoadGameScreen>())
            return;
        Show<LoadGameScreen>(canvas, "MercHavoc.LoadGame", ScreenDim, screen => screen._logger = logger);
    }

    protected override GameObject? FirstSelected => ChosenEntry();

    protected override void Build()
    {
        var window = (RectTransform)new GameObject("MercHavoc.LoadGameWindow", typeof(RectTransform)).transform;
        window.SetParent(transform, false);
        OptionsParts.Span(window, WindowMin, WindowMax);
        var column = OptionsParts.Column(Parts.Window(window), Spacing);
        column.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding + 4, Padding);

        Parts.Text(column, "Load Game", TitleSize);
        var panes = OptionsParts.Row(column, Padding);
        OptionsParts.Layout(panes).flexibleHeight = 1f;
        var left = OptionsParts.Column(panes, Spacing);
        var list = OptionsParts.Layout(left);
        list.minWidth = list.preferredWidth = ListWidth;
        list.flexibleWidth = 0f;
        list.flexibleHeight = 1f;
        Parts.Section(left, "Outfits");
        _list = Parts.ScrollList(left, 4f);
        _page = OptionsParts.Column(panes, Spacing);
        OptionsParts.Widen(_page);
        OptionsParts.Layout(_page).flexibleHeight = 1f;

        var actions = OptionsParts.Row(column, Spacing);
        OptionsParts.Size(OptionsParts.Slot(actions, ListWidth + Padding - Spacing), ListWidth + Padding - Spacing, ActionHeight);
        _continue = OptionsParts.Primary(Action(actions, "Continue", PrimaryWidth, () => Run(SessionFlow.Continue)));
        _retire = Action(actions, "Retire", ActionWidth, () => Confirm("Retire", SessionFlow.Retire));
        _delete = Action(actions, "Delete", ActionWidth, () => Confirm("Delete", SessionFlow.Delete));
        OptionsParts.Widen(OptionsParts.Slot(actions, 0f));
        Action(actions, "Back", ActionWidth, Close);

        Load();
        BuildList();
        BuildPage();
        OptionsParts.Navigable(window);
        Reveal(ChosenEntry());
    }

    protected override void Tick(bool escaped)
    {
        var events = EventSystem.current;
        if (_due)
        {
            _due = false;
            BuildList();
            BuildPage();
            OptionsParts.Navigable(_list);
            if (events != null && events.currentSelectedGameObject == null)
                events.SetSelectedGameObject(ChosenEntry());
            Reveal(ChosenEntry());
        }

        // An entry the keyboard or the gamepad selects is shown too.
        var selected = events == null ? null : events.currentSelectedGameObject;
        if (selected == _revealed)
            return;
        _revealed = selected;
        if (selected != null && _entries.Any(entry => entry.Entry != null && entry.Entry.gameObject == selected))
            Reveal(selected);
    }

    private static void Reveal(GameObject? entry)
    {
        if (entry != null)
            OptionsParts.Reveal((RectTransform)entry.transform);
    }

    private Button Action(Transform row, string label, float width, Action onClick)
    {
        var slot = OptionsParts.Slot(row, width);
        OptionsParts.Size(slot, width, ActionHeight);
        return Parts.Button(slot, label, onClick);
    }

    // Lists the outfits again, keeping the chosen one if it is still there, else choosing the one now in its place.
    private void Load()
    {
        var at = _slots.ToList().FindIndex(slot => slot.Id == _chosen);
        try
        {
            _slots = SessionFlow.Slots();
        }
        catch (Exception e)
        {
            _slots = [];
            _logger.Error("Could not list outfit slots", e);
        }

        if (_slots.All(slot => slot.Id != _chosen))
            _chosen = (at >= 0 && _slots.Count > 0 ? _slots[Math.Min(at, _slots.Count - 1)] : Slot.ToContinue(_slots) ?? _slots.FirstOrDefault())?.Id;
    }

    private Slot? Chosen => _slots.FirstOrDefault(slot => slot.Id == _chosen);

    private GameObject? ChosenEntry()
    {
        var entry = _entries.FirstOrDefault(entry => entry.Id == _chosen).Entry;
        return entry == null ? null : entry.gameObject;
    }

    private void BuildList()
    {
        Clear(_list);
        _entries.Clear();
        foreach (var slot in _slots)
        {
            var tone = IsProblem(slot) ? OptionsParts.EntryProblemColor : (Color?)null;
            var entry = Parts.Entry(_list, slot.Metadata.Name, slot.Status, () => Choose(slot.Id), slot.Id == _chosen, tone);
            _entries.Add((slot.Id, entry));
        }
    }

    private void Choose(SlotId id)
    {
        if (id == _chosen)
            return;
        try
        {
            _chosen = id;
            foreach (var (slot, entry) in _entries)
                Parts.MarkEntry(entry, slot == id);
            BuildPage();
            Reveal(ChosenEntry());
        }
        catch (Exception e)
        {
            _logger.Error("Could not show the outfit chosen", e);
            _due = true;
        }
    }

    private void BuildPage()
    {
        Clear(_page);
        var chosen = Chosen;
        Show(_continue, chosen is { CanContinue: true });
        Show(_retire, chosen is { CanContinue: true });
        Show(_delete, chosen != null);
        if (chosen == null)
        {
            Parts.Text(_page, "No outfits", color: OptionsParts.MutedColor);
            return;
        }

        Parts.Text(_page, chosen.Metadata.Name, TitleSize);
        Parts.Section(_page, "Outfit");
        Property("Status", chosen.Status, IsProblem(chosen) ? OptionsParts.ProblemColor : null);
        Property("Scenario", ScenarioName(chosen.Metadata.ScenarioId));
        if (chosen.Company.Company is { } company)
            Property("Units", company.Units.Count.ToString());
        Property("Last Played", chosen.Metadata.LastPlayedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
        Property("Founded", chosen.Metadata.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd"));
    }

    private void Property(string label, string value, Color? tone = null)
    {
        var row = OptionsParts.Row(_page, Spacing);
        var name = Parts.Text(row, label, color: OptionsParts.MutedColor);
        OptionsParts.Size(name, LabelWidth, OptionsParts.LineHeight);
        OptionsParts.Widen(Parts.Text(row, value, color: tone));
    }

    // Shows or hides the button with its place in the row.
    private static void Show(Button button, bool shown) => button.transform.parent.gameObject.SetActive(shown);

    // A bankrupt outfit and one that can't be read show in the problem colour; a retired one doesn't.
    private static bool IsProblem(Slot slot) =>
        slot.Company.Company is not { } company || company.End is { Reason: OutfitEndReason.Bankrupt };

    private static string ScenarioName(string? id) =>
        id == null ? "Unknown" : StartingScenarios.All.FirstOrDefault(scenario => scenario.Id == id)?.Name ?? id;

    private void Confirm(string verb, Action<SlotId> action)
    {
        if (Chosen is not { } chosen)
            return;
        ShowSafely(() => ConfirmDialog.Confirm(RootCanvas, $"{verb} {chosen.Metadata.Name}?", verb, () => Run(action)));
    }

    // Runs the action on the chosen outfit and lists the outfits again; a refusal shows in a notice.
    private void Run(Action<SlotId> action)
    {
        if (_chosen is not { } id)
            return;
        var problem = MenuAction.Run(() => action(id), _logger);
        if (!SessionFlow.OnTitleScreen || this == null)
            return;
        if (problem == null && SessionFlow.Loading)
        {
            Freeze();
            return;
        }

        Load();
        _due = true;
        if (problem != null)
            ShowSafely(() => ConfirmDialog.Notice(RootCanvas, problem));
    }

    private void ShowSafely(Action show)
    {
        try
        {
            show();
        }
        catch (Exception e)
        {
            _logger.Error("Could not show the confirmation panel", e);
        }
    }

    private static void Clear(Transform parent)
    {
        for (var i = parent.childCount - 1; i >= 0; i--)
            DestroyImmediate(parent.GetChild(i).gameObject);
    }
}
