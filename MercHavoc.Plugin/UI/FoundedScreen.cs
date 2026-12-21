using System;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The title screen's Outfit Founded screen, a modal (<see cref="OptionsModal" />) of the options panel's parts shown
///     after founding with a scenario that has picks: the outfit's name and scenario and its start as drawn
///     (<see cref="ScenarioStartView" />, what the picks drew tagged), Start, which loads the outfit, and Back, which leaves it
///     founded in the outfit list, as Escape does. A refused Start shows its reason in a notice; once the outfit loads,
///     the screen takes no more input.
/// </summary>
[Feature(TitleMenu.FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._resolutionDropdown))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._volumeSliderMaster))]
[RequiresMember(typeof(ButtonDataSetter), nameof(ButtonDataSetter._toggleInteractable))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._confirmationPanel))]
internal sealed class FoundedScreen : OptionsModal
{
    private const int Padding = 16;
    private const float Spacing = 8f;
    private const float ActionWidth = 160f;
    private const float PrimaryWidth = 200f;
    private const float ActionHeight = 40f;
    private const float TitleSize = 24f;
    private static readonly Vector2 WindowMin = new(0.1f, 0.08f);
    private static readonly Vector2 WindowMax = new(0.9f, 0.92f);

    private ILogger _logger = null!;
    private FoundedOutfit _founded = null!;
    private Button _start = null!;

    /// <summary>Shows <paramref name="founded" /> over the title screen's root canvas <paramref name="canvas" />.</summary>
    public static void Open(Canvas canvas, FoundedOutfit founded, ILogger logger) =>
        Show<FoundedScreen>(canvas, "MercHavoc.OutfitFounded", ScreenDim, screen =>
        {
            screen._logger = logger;
            screen._founded = founded;
        });

    protected override GameObject? FirstSelected => _start == null ? null : _start.gameObject;

    protected override void Build()
    {
        var window = (RectTransform)new GameObject("MercHavoc.OutfitFoundedWindow", typeof(RectTransform)).transform;
        window.SetParent(transform, false);
        OptionsParts.Span(window, WindowMin, WindowMax);
        var column = OptionsParts.Column(Parts.Window(window), Spacing);
        column.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding + 4, Padding);

        Parts.Text(column, "Outfit Founded", TitleSize);
        var page = Parts.ScrollList(column, Spacing);
        Parts.Text(page, _founded.Slot.Metadata.Name, TitleSize);
        Parts.Text(page, _founded.Scenario.Name, color: OptionsParts.MutedColor);
        try
        {
            ScenarioStartView.Build(Parts, page, _founded.Scenario.StartingFunds, _founded.Start);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not show the start of outfit '{_founded.Slot.Metadata.Name}'", e);
        }

        var actions = OptionsParts.Row(column, Spacing);
        OptionsParts.Widen(OptionsParts.Slot(actions, 0f));
        _start = OptionsParts.Primary(Action(actions, "Start", PrimaryWidth, StartOutfit));
        Action(actions, "Back", ActionWidth, Close);
        OptionsParts.Navigable(window);
    }

    private Button Action(Transform row, string label, float width, Action onClick)
    {
        var slot = OptionsParts.Slot(row, width);
        OptionsParts.Size(slot, width, ActionHeight);
        return Parts.Button(slot, label, onClick);
    }

    private void StartOutfit()
    {
        var problem = MenuAction.Run(() => SessionFlow.Continue(_founded.Slot.Id), _logger);
        if (!SessionFlow.OnTitleScreen || this == null)
            return;
        if (problem == null)
        {
            Freeze();
            return;
        }

        try
        {
            ConfirmDialog.Notice(RootCanvas, problem);
        }
        catch (Exception e)
        {
            _logger.Error("Could not show why the outfit could not start", e);
        }
    }
}
