using System;
using System.Collections.Generic;
using MercHavoc.Common.Gui;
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
///     The title screen's game menu: Continue loads the most recently played outfit, New Game opens the founding screen
///     (<see cref="NewGameScreen" />) and Load Game the outfit list (<see cref="LoadGameScreen" />), which is disabled while
///     there are no outfits. Founding with a scenario that has picks shows the outfit's start (<see cref="FoundedScreen" />)
///     before the outfit starts. A failed Continue shows in the title's confirmation panel (<see cref="ConfirmDialog" />).
/// </summary>
[Feature(FeatureName)]
internal sealed class TitleMenu : MonoBehaviour
{
    /// <summary>The self-check feature of the title screen's buttons.</summary>
    public const string FeatureName = "Title screen";

    private ILogger _logger = null!;
    private Canvas? _canvas;
    private Button? _continueButton;
    private Button? _loadGameButton;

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
        menu._canvas = panel.GetComponentInParent<Canvas>(true).rootCanvas;
        (menu._continueButton, menu._loadGameButton) = TitleButtons.TakeOver(panel, menu.ContinueLatest, menu.OpenNewGame, menu.OpenLoadGame);
        menu.RefreshSlots();
        menu.WarmUp();
    }

    /// <summary>
    ///     Founds an outfit with <paramref name="settings" /> as New Game's "Found Outfit" does: one of a scenario without
    ///     picks starts at once, one with picks first shows its start in the "Outfit Founded" screen. Founding throws when it
    ///     fails; an outfit founded that fails to start shows why in a notice over the title screen and stays in the list.
    /// </summary>
    public static FoundedOutfit FoundOutfit(string name, string? scenarioId, OutfitSettings settings)
    {
        var menu = _instance != null ? _instance : throw new InvalidOperationException("The title menu isn't running.");
        var founded = SessionFlow.Found(name, scenarioId, settings);
        menu.RefreshSlots();
        if (!founded.Scenario.HasPicks)
        {
            if (MenuAction.Run(() => SessionFlow.Continue(founded.Slot.Id), menu._logger) is { } problem)
                menu.Show(canvas => ConfirmDialog.Notice(canvas, problem), "why the outfit could not start");
            return founded;
        }

        menu.Show(canvas => FoundedScreen.Open(canvas, founded, menu._logger), "Outfit Founded");
        return founded;
    }

    // Works out the scenarios New Game offers as the title screen starts, so its first opening doesn't.
    private void WarmUp()
    {
        try
        {
            _ = StartingScenarios.Offered;
        }
        catch (Exception e)
        {
            _logger.Error("Could not work out the starting scenarios ahead", e);
        }
    }

    private void ContinueLatest()
    {
        if (MenuAction.Run(() => SessionFlow.ContinueLatest(), _logger) is not { } problem)
            return;
        Show(canvas => ConfirmDialog.Notice(canvas, problem), "why Continue failed");
    }

    private void OpenNewGame() => Show(canvas => NewGameScreen.Open(canvas, _logger), "New Game");

    private void OpenLoadGame() => Show(canvas => LoadGameScreen.Open(canvas, _logger), "Load Game");

    // Shows a screen over the title screen; a failure is logged.
    private void Show(Action<Canvas> open, string what)
    {
        try
        {
            open(_canvas != null ? _canvas : throw new InvalidOperationException("The title screen has no canvas."));
        }
        catch (Exception e)
        {
            _logger.Error($"Could not show {what}", e);
        }
    }

    // Enables Continue only when there is an outfit to continue, and Load Game when there is an outfit.
    private void RefreshSlots()
    {
        IReadOnlyList<Slot> slots;
        try
        {
            slots = SessionFlow.Slots();
        }
        catch (Exception e)
        {
            slots = [];
            _logger.Error("Could not list outfit slots", e);
        }

        if (_continueButton != null)
            _continueButton.interactable = Slot.ToContinue(slots) != null;
        if (_loadGameButton != null)
            _loadGameButton.interactable = slots.Count > 0;
    }
}
